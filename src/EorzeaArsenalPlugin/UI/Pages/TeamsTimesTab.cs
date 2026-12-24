using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The "Zeiten" tab of the Teams page (server 1.5): open polls answered with a choice of three and from the
/// player's own times, "not tonight", the player's times read-only (the plan of this week and the next,
/// the absences) and the team's next evening in numbers. Painting plans, the rhythm and settling polls stay
/// on the website, which a link opens.
/// </summary>
/// <remarks>
/// <para>
/// Reads follow the contract's limits: the polls when the tab opens and after an answer, never on a short
/// timer, and never twice within ten seconds; the team's pulse every ten seconds while the tab is drawn,
/// and the rest only read again when its mark changed.
/// </para>
/// <para>
/// The player's times are shown as text, as in 1.x: which plan holds this week and the next. Painting stays on
/// the website, which a link opens.
/// </para>
/// </remarks>
public sealed class TeamsTimesTab
{
    private const long PollsMinGapMs = 10_000;
    private const long PulseGapMs = 10_000;
    private const string NotTonightConfirm = "##notTonight";
    private const string DeleteConfirm = "##deleteMyAbsence";

    private readonly Localizer _localizer;
    private readonly TeamsService _teams;
    private readonly WaitingCounter _waiting;
    private readonly Action<string, bool> _notify;
    private readonly Func<string, bool> _hasFeature;
    private readonly Action<string> _openApp;
    private readonly ILog _log;

    private volatile IReadOnlyList<Poll>? _polls;
    private volatile string? _pollsError;
    private volatile bool _pollsLoading;
    private long _pollsReadTicks;
    private bool _pollsDue = true;

    private volatile MyAvailability? _times;
    private volatile string? _timesError;
    private volatile bool _timesLoading;
    private bool _timesDue = true;

    private volatile TeamWeek? _week;
    private volatile TeamWeek? _nextWeek;
    private volatile bool _weekLoading;
    private long _weekTeamId;
    private bool _weekDue = true;

    private long _pulseTeamId;
    private string? _pulseMark;
    private long _pulseTicks;
    private volatile bool _pulseRunning;

    // Counts the times everything was let go, so a read under way does not bring an old account's names back.
    private volatile int _epoch;

    private volatile bool _busy;
    private volatile string? _message;
    private long _confirmNotTonight; // 0 = every team, else the team

    // The own absence whose deletion waits for its confirmation, and its dates for the question.
    private long _confirmDelete;
    private string _confirmDeleteText = string.Empty;

    /// <summary>Creates the tab.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="teams">The teams service (holds the key).</param>
    /// <param name="waiting">The waiting counts, expired after an answer.</param>
    /// <param name="hasFeature">Whether the server lists a feature.</param>
    /// <param name="openApp">Opens a path of the website (starting with <c>/</c>).</param>
    /// <param name="notify">Shows a write's outcome as a toast (from any thread).</param>
    /// <param name="log">Diagnostics sink.</param>
    public TeamsTimesTab(Localizer localizer, TeamsService teams, WaitingCounter waiting, Func<string, bool> hasFeature, Action<string> openApp, Action<string, bool> notify, ILog log)
    {
        _localizer = localizer;
        _teams = teams;
        _waiting = waiting;
        _hasFeature = hasFeature;
        _openApp = openApp;
        _notify = notify;
        _log = log;
    }

    /// <summary>Whether the server offers anything this tab shows.</summary>
    public bool Offered => _hasFeature(FeatureNames.TeamAvailability) || _hasFeature(FeatureNames.Polls);

    private bool PollsOffered => _hasFeature(FeatureNames.Polls);

    private bool TimesOffered => _hasFeature(FeatureNames.TeamAvailability);

    private string T(string key) => _localizer.Get(key);

    private bool German => _localizer.Language == Localizer.German;

    /// <summary>The player's own times as last read, or <see langword="null"/>; the events tab marks absences from them.</summary>
    public MyAvailability? Times => _times;

    /// <summary>Starts a read of the own times when none is held, for a tab other than this one.</summary>
    public void EnsureTimes()
    {
        if (_times is null && _timesError is null)
        {
            LoadTimesIfDue();
        }
    }

    /// <summary>Reads everything again on the next draw (the refresh button, or the tab being opened).</summary>
    public void Invalidate()
    {
        _pollsDue = true;
        _timesDue = true;
        _weekDue = true;
    }

    /// <summary>Told after an absence was written here, so the absence tab reads again.</summary>
    internal Action? AbsencesChanged { get; init; }

    /// <summary>An absence was written on the absence tab: the own times and the team's week count with it.</summary>
    public void AbsencesWritten()
    {
        _timesDue = true;
        _weekDue = true;
    }

    /// <summary>Lets go of everything read, names included, after the key went away.</summary>
    public void Forget()
    {
        _epoch++;
        _polls = null;
        _pollsError = null;
        _pollsReadTicks = 0;
        _times = null;
        _timesError = null;
        _week = null;
        _nextWeek = null;
        _weekTeamId = 0;
        _pulseTeamId = 0;
        _pulseMark = null;
        _message = null;
        Invalidate();
    }

    /// <summary>Draws the tab for one team.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="teamId">The team chosen on the page.</param>
    public void Draw(ArFrame ar, long teamId)
    {
        Pulse(teamId);
        LoadDue(teamId);

        if (_message is { } message)
        {
            // Only what went wrong; a write that went through says so as a toast, as on the events tab.
            ar.Callout(T(LocKeys.TeamsTabTimes), message, CalloutKind.Warning);
        }

        // The main window's content scrolls; the tab draws no scroll region of its own.
        if (PollsOffered)
        {
            DrawPolls(ar, teamId);
            ar.Divider();
        }

        if (TimesOffered)
        {
            DrawNotTonight(ar, teamId);
            ar.Gap();
            DrawMyTimes(ar, teamId);
            ar.Divider();
            DrawEvening(ar, teamId);
        }
    }

    // --- Loading ------------------------------------------------------------------------------------

    private void Pulse(long teamId)
    {
        var now = Environment.TickCount64;
        if (_pulseRunning || (teamId == _pulseTeamId && now - _pulseTicks < PulseGapMs))
        {
            return;
        }

        if (teamId != _pulseTeamId)
        {
            _pulseTeamId = teamId;
            _pulseMark = null;
            _weekDue = true;
        }

        _pulseTicks = now;
        _pulseRunning = true;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _teams.GetTeamPulseAsync(teamId, CancellationToken.None).ConfigureAwait(false);
                if (result.IsSuccess && result.Value?.Data?.Mark is { } mark && teamId == _pulseTeamId)
                {
                    // Only a different mark is a reason to read again; the first one only sets the baseline.
                    if (_pulseMark is not null && _pulseMark != mark)
                    {
                        Invalidate();
                    }

                    _pulseMark = mark;
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Team pulse failed: {ex.GetType().Name}.");
            }
            finally
            {
                _pulseRunning = false;
            }
        });
    }

    private void LoadDue(long teamId)
    {
        var now = Environment.TickCount64;
        if (PollsOffered && _pollsDue && !_pollsLoading && now - _pollsReadTicks >= PollsMinGapMs)
        {
            _pollsDue = false;
            _pollsReadTicks = now;
            _pollsLoading = true;
            var epoch = _epoch;
            _ = Task.Run(async () =>
            {
                try
                {
                    var result = await _teams.GetMyPollsAsync(CancellationToken.None).ConfigureAwait(false);
                    if (epoch != _epoch)
                    {
                        return;
                    }

                    if (result.IsSuccess)
                    {
                        _polls = result.Value?.All ?? [];
                        _pollsError = null;
                    }
                    else
                    {
                        _pollsError = ErrorText(result.Error);
                    }
                }
                catch (Exception ex)
                {
                    _log.Error($"Polls read failed: {ex.GetType().Name}.");
                }
                finally
                {
                    _pollsLoading = false;
                }
            });
        }

        LoadTimesIfDue();

        if (TimesOffered && (_weekDue || _weekTeamId != teamId) && !_weekLoading)
        {
            _weekDue = false;
            if (_weekTeamId != teamId)
            {
                // The last team's evening does not stand under this one's name while it loads.
                _week = null;
                _nextWeek = null;
            }

            _weekTeamId = teamId;
            _weekLoading = true;
            var epoch = _epoch;
            _ = Task.Run(async () =>
            {
                try
                {
                    var result = await _teams.GetTeamAvailabilityAsync(teamId, null, CancellationToken.None).ConfigureAwait(false);
                    var week = result.IsSuccess ? result.Value?.Data : null;
                    TeamWeek? next = null;

                    // With nothing left this week, the evening to show is next week's first.
                    if (week is not null && AvailabilityRules.NextEvent(week, DateTime.Now) is null &&
                        DateOnly.TryParseExact(week.Week, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var monday))
                    {
                        var following = await _teams.GetTeamAvailabilityAsync(
                            teamId, monday.AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), CancellationToken.None).ConfigureAwait(false);
                        next = following.IsSuccess ? following.Value?.Data : null;
                    }

                    if (teamId == _weekTeamId && epoch == _epoch)
                    {
                        _week = week;
                        _nextWeek = next;
                    }
                }
                catch (Exception ex)
                {
                    _log.Error($"Team week read failed: {ex.GetType().Name}.");
                }
                finally
                {
                    _weekLoading = false;
                }
            });
        }
    }

    /// <summary>Reads the own times when they are due and not being read.</summary>
    private void LoadTimesIfDue()
    {
        if (!TimesOffered || !_timesDue || _timesLoading)
        {
            return;
        }

        _timesDue = false;
        _timesLoading = true;
        var epoch = _epoch;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _teams.GetMyAvailabilityAsync(CancellationToken.None).ConfigureAwait(false);
                if (epoch != _epoch)
                {
                    return;
                }

                if (result.IsSuccess)
                {
                    _times = result.Value?.Data;
                    _timesError = null;
                }
                else
                {
                    _timesError = ErrorText(result.Error);
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Times read failed: {ex.GetType().Name}.");
            }
            finally
            {
                _timesLoading = false;
            }
        });
    }

    // --- Polls --------------------------------------------------------------------------------------

    private void DrawPolls(ArFrame ar, long teamId)
    {
        ar.Heading(T(LocKeys.TimesPolls));

        if (_pollsError is { } error)
        {
            ar.Callout(T(LocKeys.TimesPolls), error, CalloutKind.Error);
            return;
        }

        var polls = _polls;
        if (polls is null)
        {
            ar.Caption(T(LocKeys.TeamsLoading));
            return;
        }

        var shown = polls.Where(AvailabilityRules.Shows).OrderBy(p => p.TeamId == teamId ? 0 : 1).ToList();
        if (shown.Count == 0)
        {
            ar.Caption(T(LocKeys.TimesNoPolls));
            return;
        }

        foreach (var poll in shown)
        {
            ImGui.PushID($"poll_{poll.Id}");
            using (ar.Card())
            {
                DrawPoll(ar, poll, teamId);
            }

            ImGui.PopID();
            ar.Gap();
        }
    }

    private void DrawPoll(ArFrame ar, Poll poll, long teamId)
    {
        var title = poll.Title ?? $"#{poll.Id}";
        if (poll.TeamId != teamId && !string.IsNullOrEmpty(poll.TeamName))
        {
            title = $"{title}   ·   {poll.TeamName}";
        }

        ImGui.TextUnformatted(title);
        ar.Caption($"{_localizer.Get(LocKeys.TimesClosesAt, DateTimeText(poll.ClosesAt))}   ·   {_localizer.Get(LocKeys.TimesAnswered, poll.Answered, poll.Of)}");
        if (!string.IsNullOrWhiteSpace(poll.Note))
        {
            ar.Paragraph(poll.Note!, ar.Style.TextMuted);
        }

        // An open week is asked first: the times cannot speak for a week whose plan is not chosen yet.
        var openWeeks = poll.MyOpenWeeks ?? [];
        foreach (var week in openWeeks)
        {
            DrawOpenWeek(ar, week);
        }

        foreach (var option in AvailabilityRules.VisibleOptions(poll))
        {
            ImGui.PushID($"opt_{option.Id}");
            DrawOption(ar, poll, option);
            ImGui.PopID();
        }

        // A greyed button says why (on hover and in a line below): the player could not tell what it waits for.
        var fromTimes = AvailabilityRules.AnswersFromTimes(poll);
        string? blocked = null;
        if (openWeeks.Count > 0)
        {
            blocked = T(LocKeys.TimesFromTimesWeekFirst);
        }
        else if (fromTimes.Count == 0)
        {
            blocked = poll.Options.Any(o => o.Mine is null && AvailabilityRules.TakesAnswers(o))
                ? T(LocKeys.TimesFromTimesNoTimes)
                : T(LocKeys.TimesFromTimesNoneOpen);
        }

        if (_busy)
        {
            ar.Button(T(LocKeys.TimesAnswerFromTimes), ButtonKind.Tonal, enabled: false);
        }
        else if (ar.Button(T(LocKeys.TimesAnswerFromTimes), blocked, ButtonKind.Tonal))
        {
            AnswerMany(poll.TeamId, poll.Id, [.. fromTimes.Select(a => (a.OptionId, (string?)a.Answer))]);
        }

        ar.GroupGap();
        if (ar.Link($"{T(LocKeys.TeamsOpenWeb)}##pollweb", LinkKind.External))
        {
            _openApp($"/teams/{poll.TeamId}/zeiten?poll={poll.Id}");
        }

        // The reason under both buttons, so the website link stays beside the button it belongs to.
        if (!_busy && blocked is not null)
        {
            ar.Caption(blocked);
        }
    }

    private void DrawOpenWeek(ArFrame ar, OpenWeek week)
    {
        ar.Badge(_localizer.Get(LocKeys.TimesOpenWeek, DateText(week.Week)), BadgeState.Wait);
        foreach (var plan in week.Plans)
        {
            ImGui.SameLine();
            if (ar.Button($"{plan.Name ?? $"#{plan.Id}"}##ow_{week.Week}_{plan.Id}", ButtonKind.Tonal, enabled: !_busy))
            {
                SetWeek(week.Week!, plan.Id, week.TeamId);
            }
        }
    }

    private void DrawOption(ArFrame ar, Poll poll, PollOption option)
    {
        ImGui.Bullet();
        ImGui.SameLine();
        ImGui.TextUnformatted(OptionText(option));

        // The counts that are not zero, written as on the events tab.
        var counts = option.Counts ?? new PollCounts();
        if (CountsText.Answers(counts.Yes, counts.Maybe, counts.No, 0, _localizer) is { } line)
        {
            ImGui.SameLine();
            ar.Caption(line);
        }

        if (option.Best)
        {
            ImGui.SameLine();
            ar.Badge(T(LocKeys.TimesBest), BadgeState.Ok, compact: true);
        }

        if (option.BelowMin)
        {
            ImGui.SameLine();
            ar.Badge(T(LocKeys.TimesBelowMin), BadgeState.Neutral, compact: true);
        }

        ImGui.Indent();
        if (option.Chosen)
        {
            ar.Badge(T(LocKeys.TimesChosen), BadgeState.Ok, compact: true);
            ImGui.Unindent();
            return;
        }

        DrawAnswer(ar, poll, option);

        if (FitText(option.MyFit) is { } fit)
        {
            ImGui.SameLine();
            ar.RowText(fit, ar.Style.TextMuted);
        }

        ImGui.Unindent();
    }

    /// <summary>
    /// The player's answer to a poll's date as one choice of three, the same control as a date's answer on the
    /// events tab (2.0 review, round 2: every yes / maybe / no is that control), none chosen while unanswered.
    /// A click on the chosen answer takes it back: the poll takes an empty answer.
    /// </summary>
    private void DrawAnswer(ArFrame ar, Poll poll, PollOption option)
    {
        string[] answers = [AvailabilityRules.Yes, AvailabilityRules.Maybe, AvailabilityRules.No];
        string[] labels = [T(LocKeys.TimesYes), T(LocKeys.TimesMaybe), T(LocKeys.TimesNo)];
        var index = Array.FindIndex(answers, a => string.Equals(a, option.Mine, StringComparison.Ordinal));
        int? chosen = index < 0 ? null : index;
        bool picked;
        using (ImRaii.Disabled(_busy))
        {
            picked = ar.SegmentedControl("##answer", ref chosen, labels);
        }

        if (picked && !_busy)
        {
            AnswerMany(poll.TeamId, poll.Id, [(option.Id, chosen is { } c ? answers[c] : null)]);
        }
    }

    private string OptionText(PollOption option)
    {
        var hours = Hours(option.Time, option.EndTime);
        if (!string.Equals(option.Kind, "weekly", StringComparison.Ordinal))
        {
            return $"{DayAndDate(option.FirstDate)} {hours}";
        }

        // As the server writes it: the days at the candidate's own time, then each day at another time.
        var dayTimes = option.DayTimes ?? [];
        var ownDays = (option.Weekdays ?? []).Where(d => !dayTimes.ContainsKey(d.ToString(CultureInfo.InvariantCulture))).Select(DayName);
        var parts = new List<string> { $"{string.Join(", ", ownDays)} {hours}".Trim() };
        foreach (var (day, time) in dayTimes.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (int.TryParse(day, NumberStyles.Integer, CultureInfo.InvariantCulture, out var weekday))
            {
                parts.Add($"{DayName(weekday)} {Hours(time.Time, time.EndTime)}");
            }
        }

        return $"{T(LocKeys.TimesWeekly)} {string.Join(", ", parts)} {_localizer.Get(LocKeys.TimesFromDate, DayAndDate(option.FirstDate))}";
    }

    private string? FitText(PollFit? fit) => fit?.State switch
    {
        "yes" => T(LocKeys.TimesFitYes),
        "maybe" => T(LocKeys.TimesFitMaybe),
        "no" => T(LocKeys.TimesFitNo),
        "unclear" => T(LocKeys.TimesFitUnclear),
        "mixed" => _localizer.Get(LocKeys.TimesFitMixed, fit.Fits, fit.Of),
        _ => null,
    };

    private void AnswerMany(long teamId, long pollId, IReadOnlyList<(long OptionId, string? Answer)> answers)
    {
        _busy = true;
        _message = null;
        _ = Task.Run(async () =>
        {
            try
            {
                ApiError? error = null;
                var success = true;
                foreach (var (optionId, answer) in answers)
                {
                    var result = await _teams.AnswerPollAsync(teamId, pollId, optionId, answer, CancellationToken.None).ConfigureAwait(false);
                    if (!result.IsSuccess)
                    {
                        success = false;
                        error = result.Error;
                        break;
                    }
                }

                Report(success, error);
            }
            catch (Exception ex)
            {
                _log.Error($"Poll answer failed: {ex.GetType().Name}.");
                _message = T(LocKeys.TeamsErrorGeneric);
            }
            finally
            {
                // Read again after an answer, as the contract asks; the counts change with it.
                _pollsDue = true;
                _pollsReadTicks = 0;
                _waiting.Expire();
                _busy = false;
            }
        });
    }

    private void SetWeek(string week, long? planId, long? teamId)
    {
        _busy = true;
        _message = null;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _teams.SetWeekPlanAsync(new AvailabilityWeekRequest { Week = week, PlanId = planId, TeamId = teamId }, CancellationToken.None).ConfigureAwait(false);
                Report(result.IsSuccess, result.Error);
            }
            catch (Exception ex)
            {
                _log.Error($"Week plan failed: {ex.GetType().Name}.");
                _message = T(LocKeys.TeamsErrorGeneric);
            }
            finally
            {
                _pollsDue = true;
                _pollsReadTicks = 0;
                _timesDue = true;
                _busy = false;
            }
        });
    }

    // --- Not tonight ---------------------------------------------------------------------------------

    private void DrawNotTonight(ArFrame ar, long teamId)
    {
        // Under a heading of their own, with what a press does behind the question mark: between the polls and
        // the own times the two buttons stood without saying what they belong to (2.0 review).
        ar.Heading(T(LocKeys.TimesTonight));
        ImGui.SameLine();
        ar.HelpMarker(T(LocKeys.TimesTonightHint));

        // A press tells the schedule managers, and the team's channel too, so it asks once before it goes.
        if (ar.Button(T(LocKeys.TimesNotTonight), ButtonKind.Tonal, enabled: !_busy))
        {
            _confirmNotTonight = 0;
            ar.OpenConfirm(NotTonightConfirm);
        }

        ImGui.SameLine();
        if (ar.Button(T(LocKeys.TimesNotTonightTeam), ButtonKind.Tonal, enabled: !_busy))
        {
            _confirmNotTonight = teamId;
            ar.OpenConfirm(NotTonightConfirm);
        }

        if (ar.ConfirmDialog(NotTonightConfirm, T(LocKeys.TimesNotTonight), T(LocKeys.TimesNotTonightConfirm), T(LocKeys.TimesConfirm)) == ConfirmResult.Confirmed && !_busy)
        {
            NotTonight(_confirmNotTonight == 0 ? null : _confirmNotTonight);
        }
    }

    /// <summary>How a write ended: a toast when it went through, a callout on the tab when it did not. Any thread.</summary>
    private void Report(bool success, ApiError? error)
    {
        if (success)
        {
            _notify(T(LocKeys.TeamsSaved), true);
        }
        else
        {
            _message = ErrorText(error);
        }
    }

    private void NotTonight(long? teamId)
    {
        _busy = true;
        _message = null;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _teams.NotTonightAsync(teamId, CancellationToken.None).ConfigureAwait(false);
                Report(result.IsSuccess, result.Error);
            }
            catch (Exception ex)
            {
                _log.Error($"Not tonight failed: {ex.GetType().Name}.");
                _message = T(LocKeys.TeamsErrorGeneric);
            }
            finally
            {
                _timesDue = true;
                _weekDue = true;
                AbsencesChanged?.Invoke();
                _teams.RequestPoll(force: true);
                _waiting.Expire();
                _busy = false;
            }
        });
    }

    // --- My times -----------------------------------------------------------------------------------

    private void DrawMyTimes(ArFrame ar, long teamId)
    {
        ar.Heading(T(LocKeys.TimesMine));

        if (_timesError is { } error)
        {
            ar.Callout(T(LocKeys.TimesMine), error, CalloutKind.Error);
            return;
        }

        var times = _times;
        if (times is null)
        {
            ar.Caption(T(LocKeys.TeamsLoading));
            return;
        }

        var scope = AvailabilityRules.ScopeFor(times, teamId);
        if (scope is null || scope.Plans.Count == 0 ||
            !DateOnly.TryParseExact(times.ThisWeek, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var thisWeek))
        {
            ar.Caption(T(LocKeys.TimesNoTimes));
        }
        else
        {
            ar.Paragraph(_localizer.Get(LocKeys.TimesThisWeek, WeekText(AvailabilityRules.PlanForWeek(scope, thisWeek))), ar.Style.Text);
            var next = thisWeek.AddDays(7);
            ar.Paragraph(_localizer.Get(LocKeys.TimesNextWeek, WeekText(AvailabilityRules.PlanForWeek(scope, next))), ar.Style.Text);

            // Setting the plan of the coming week is the one edit the plugin offers; painting stays on the site.
            if (scope.Plans.Count > 1)
            {
                ar.RowText(T(LocKeys.TimesSetWeek), ar.Style.TextMuted);
                foreach (var plan in scope.Plans)
                {
                    ImGui.SameLine();
                    if (ar.Button($"{plan.Name ?? $"#{plan.Id}"}##nw_{plan.Id}", ButtonKind.Tonal, enabled: !_busy))
                    {
                        SetWeek(next.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), plan.Id, scope.TeamId);
                    }
                }
            }
        }

        if (ar.Link($"{T(LocKeys.TimesEditOnSite)}##editsite", LinkKind.External))
        {
            _openApp("/konto");
        }

        if (times.Absences.Count == 0)
        {
            return;
        }

        ar.Gap();
        ar.Caption(T(LocKeys.TimesMyAbsences));
        foreach (var absence in times.Absences.OrderBy(a => a.FromDate, StringComparer.Ordinal))
        {
            ImGui.PushID($"myabs_{absence.Id}");
            ar.RowText(AbsenceText(absence, times));
            ImGui.SameLine();

            // A button, and it asks first: a deleted absence is gone, and the events it covered read again.
            var clicked = ar.Button(T(LocKeys.TeamsAbsenceDelete), FontAwesomeIcon.Trash, ButtonKind.Tonal, enabled: !_busy);
            ImGui.PopID();
            if (clicked)
            {
                _confirmDelete = absence.Id;
                _confirmDeleteText = DateRange(absence);
                ar.OpenConfirm(DeleteConfirm);
            }
        }

        if (ar.ConfirmDialog(DeleteConfirm, T(LocKeys.TeamsAbsenceDelete), _localizer.Get(LocKeys.TeamsAbsenceDeleteAsk, _confirmDeleteText), T(LocKeys.TeamsAbsenceDelete), destructive: true) == ConfirmResult.Confirmed
            && !_busy && _confirmDelete != 0)
        {
            DeleteAbsence(_confirmDelete);
            _confirmDelete = 0;
        }
    }

    /// <summary>An absence's dates, "30.12. - 02.01." or the one day.</summary>
    private string DateRange(Absence absence) =>
        absence.FromDate == absence.ToDate ? DateText(absence.FromDate) : $"{DateText(absence.FromDate)} - {DateText(absence.ToDate)}";

    private string WeekText(WeekPlan week) => week.Source switch
    {
        WeekPlanSource.Unclear => T(LocKeys.TimesWeekOpen),
        WeekPlanSource.Grundplan => _localizer.Get(LocKeys.TimesGrundplan, week.Plan?.Name ?? string.Empty),
        WeekPlanSource.None => T(LocKeys.TimesWeekOpen),
        _ => week.Plan?.Name ?? string.Empty,
    };

    private string AbsenceText(Absence absence, MyAvailability times)
    {
        var parts = new List<string> { DateRange(absence) };
        if (!string.IsNullOrEmpty(absence.FromTime) && !string.IsNullOrEmpty(absence.ToTime))
        {
            parts.Add(AbsenceRules.RunsPastMidnight(absence.FromTime, absence.ToTime)
                ? $"{absence.FromTime}-{absence.ToTime} ({T(LocKeys.TeamsAbsenceNextDay)})"
                : $"{absence.FromTime}-{absence.ToTime}");
        }

        if (!AbsenceRules.CountsAsAway(absence.Level))
        {
            parts.Add(absence.Level == AbsenceRules.LevelCan ? T(LocKeys.TeamsAbsenceLevelCan) : T(LocKeys.TeamsAbsenceLevelIfNeeded));
        }

        parts.Add(absence.TeamId is null or 0
            ? T(LocKeys.TeamsAbsenceAllTeams)
            : times.Teams.FirstOrDefault(t => t.Id == absence.TeamId)?.Name ?? $"#{absence.TeamId}");

        if (!string.IsNullOrWhiteSpace(absence.Note))
        {
            parts.Add(absence.Note);
        }

        return string.Join(" · ", parts);
    }

    private void DeleteAbsence(long absenceId)
    {
        _busy = true;
        _message = null;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _teams.DeleteMyAbsenceAsync(absenceId, CancellationToken.None).ConfigureAwait(false);
                Report(result.IsSuccess, result.Error);
            }
            catch (Exception ex)
            {
                _log.Error($"Own absence delete failed: {ex.GetType().Name}.");
                _message = T(LocKeys.TeamsErrorGeneric);
            }
            finally
            {
                _timesDue = true;
                _weekDue = true;
                AbsencesChanged?.Invoke();
                _teams.RequestPoll(force: true);
                _waiting.Expire();
                _busy = false;
            }
        });
    }

    // --- The team's evening --------------------------------------------------------------------------

    private void DrawEvening(ArFrame ar, long teamId)
    {
        ar.Heading(T(LocKeys.TimesEvening));

        var week = _week;
        if (week is null || _weekTeamId != teamId)
        {
            ar.Caption(T(LocKeys.TeamsLoading));
            return;
        }

        var (shownWeek, ev) = AvailabilityRules.NextEvent(week, DateTime.Now) is { } thisOne
            ? (week, thisOne)
            : _nextWeek is { } next && next.Events.Count > 0
                ? (next, next.Events.OrderBy(e => e.Date, StringComparer.Ordinal).ThenBy(e => e.Time, StringComparer.Ordinal).First())
                : (week, null);

        if (ev is null)
        {
            ar.Caption(T(LocKeys.TimesEveningNone));
        }
        else
        {
            ar.Paragraph($"{ev.Title ?? $"#{ev.EventId}"}   ·   {DayAndDate(ev.Date)} {Hours(ev.Time, ev.EndTime)}", ar.Style.Text);
            // The parts that are not zero; the core's size is their sum, so it is not said again beside them.
            if (AvailabilityRules.AtStart(shownWeek, ev) is { } counts && CountsText.AtStart(counts, _localizer) is { } parts)
            {
                ar.Paragraph(_localizer.Get(LocKeys.TimesEveningCore, parts), ar.Style.TextMuted);
            }
        }

        // Counted over every member, not the core, and it says so: "of 4 in the core" beside "5 of 5" read as
        // two numbers for the same group.
        if (shownWeek.Missing is { Count: > 0 } missing)
        {
            var names = missing.Names is { Count: > 0 } list ? string.Join(", ", list) : null;
            var line = missing.Count < missing.Of
                ? _localizer.Get(LocKeys.TimesMissing, missing.Count, missing.Of) + (names is null ? string.Empty : $": {names}")
                : names is null ? T(LocKeys.TimesMissingAll) : _localizer.Get(LocKeys.TimesMissingNames, names);
            ar.Paragraph(line, ar.Style.TextMuted);
        }

        if (ar.Link($"{T(LocKeys.TeamsOpenWeb)}##evening", LinkKind.External))
        {
            _openApp($"/teams/{teamId}/zeiten");
        }
    }

    // --- Text helpers --------------------------------------------------------------------------------

    private CultureInfo Culture() => German ? new CultureInfo("de-DE") : new CultureInfo("en-US");

    private string DayName(int weekday) => Culture().DateTimeFormat.AbbreviatedDayNames[((weekday % 7) + 7) % 7].TrimEnd('.');

    private string DateText(string? iso) =>
        DateOnly.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString(German ? "dd.MM." : "MM/dd", CultureInfo.InvariantCulture)
            : iso ?? string.Empty;

    private string DayAndDate(string? iso) =>
        DateOnly.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? $"{DayName((int)d.DayOfWeek)} {DateText(iso)}"
            : iso ?? string.Empty;

    private string DateTimeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var space = value.IndexOf(' ', StringComparison.Ordinal);
        return space > 0 ? $"{DayAndDate(value[..space])} {value[(space + 1)..]}" : DayAndDate(value);
    }

    private static string Hours(string? from, string? to) =>
        string.IsNullOrEmpty(to) ? from ?? string.Empty : $"{from}-{to}";

    private string ErrorText(ApiError? error) => error?.Kind switch
    {
        ApiErrorKind.RateLimited => T(LocKeys.TeamsErrorRateLimited),
        ApiErrorKind.Forbidden when error.MissingScope is not null => T(LocKeys.TeamsScopeHint),
        ApiErrorKind.Forbidden => T(LocKeys.TeamsErrorForbidden),
        ApiErrorKind.Network => T(LocKeys.TeamsErrorNetwork),
        ApiErrorKind.BadRequest when error.Readable(_localizer.Language) is { } said => $"{T(LocKeys.TeamsErrorGeneric)} ({said})",
        _ => error?.StatusCode is { } status ? $"{T(LocKeys.TeamsErrorGeneric)} (HTTP {status})" : T(LocKeys.TeamsErrorGeneric),
    };
}
