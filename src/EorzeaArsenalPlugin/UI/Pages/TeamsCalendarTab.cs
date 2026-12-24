using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The calendar tab of the Teams page: every team's events (from the shared <see cref="TeamsService"/> poll) in a
/// month, one coloured mark per event in its team's colour. Clicking a day lists its events with RSVP and an "open
/// in web" link. Purely renders the server-expanded occurrences (R8/R9: no recurrence or time zone maths; dates
/// are grouped by the verbatim date string).
/// </summary>
public sealed class TeamsCalendarTab
{
    private const string CalendarId = "##teamsCalendar";

    // The calendar's width at most (the library's own limit) and the least width the day's list needs beside it.
    private const float CalendarWidth = 840f;
    private const float DayListWidth = 420f;

    private readonly TeamsService _teams;
    private readonly PluginConfig _config;
    private readonly ConfigStore _store;
    private readonly Localizer _localizer;
    private readonly ILog _log;
    private readonly Action<string> _openApp;

    // Set when the tab is opened from outside: the month shown goes back to the current one on the next draw.
    private bool _toThisMonth = true;
    private DateOnly? _selected;
    private readonly Action<string, bool> _notify;
    private readonly WaitingCounter _waiting;

    // The marks per day, worked out again only when the poll brought a new list or the theme changed.
    private IReadOnlyList<CalendarOccurrence>? _marksSource;
    private uint _marksTheme;
    private Dictionary<DateOnly, uint[]> _marks = [];

    /// <summary>Creates the tab.</summary>
    /// <param name="teams">Teams service (calendar cache and RSVP write).</param>
    /// <param name="config">Live config.</param>
    /// <param name="store">Key store.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="openApp">Opens a path of the website (starting with <c>/</c>).</param>
    /// <param name="notify">Shows an answer's outcome as a toast (from any thread).</param>
    /// <param name="waiting">What waits in the teams, read again after an answer.</param>
    public TeamsCalendarTab(TeamsService teams, PluginConfig config, ConfigStore store, Localizer localizer, ILog log, Action<string> openApp, Action<string, bool> notify, WaitingCounter waiting)
    {
        _waiting = waiting;
        _notify = notify;
        _teams = teams;
        _config = config;
        _store = store;
        _localizer = localizer;
        _log = log;
        _openApp = openApp;
    }

    private string T(string key) => _localizer.Get(key);

    private CultureInfo Culture => _localizer.Language == Localizer.German ? new CultureInfo("de-DE") : CultureInfo.InvariantCulture;

    /// <summary>
    /// What opening the calendar did as a window of its own: back to the current month, and a fresh poll
    /// requested. Called when the calendar tab is selected from outside.
    /// </summary>
    public void Reset()
    {
        _toThisMonth = true;
        if (_config is { Enabled: true, TosAccepted: true, SyncTeams: true } && _store.HasKey)
        {
            _teams.RequestPoll();
        }
    }

    /// <summary>
    /// What the page header's website link adds for this tab: the day picked here (today while none is), so the
    /// website's calendar opens at it.
    /// </summary>
    public string WebQuery =>
        $"?date={(_selected ?? DateOnly.FromDateTime(DateTime.Now)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    /// <summary>Draws the tab.</summary>
    /// <param name="ar">The frame scope.</param>
    /// <remarks>
    /// No refresh and no website link of its own: the page header right above has both, and the two pairs
    /// stood one under the other (2.0 review). On a wide window the day's events stand beside the month, on a
    /// narrow one below it. The calendar draws its own panel.
    /// </remarks>
    public void Draw(ArFrame ar)
    {
        // Two blocks without a caption ("##id", ArsenalUI 1.3): the month with its legend, beside it the day.
        // The month never wider than the room: at a narrow window its fixed width stood a few pixels past the edge and
        // the page scrolled sideways (2.0 review, round 4).
        var month = MathF.Min(CalendarWidth, ImGui.GetContentRegionAvail().X / ar.Px(1f));
        using (ar.Flow())
        {
            using (ar.FlowBlock("##month", month))
            {
                DrawMonth(ar);
                DrawLegend(ar);
            }

            using (ar.FlowBlock("##day", DayListWidth))
            {
                DrawSelectedDay(ar);
            }
        }
    }

    private void DrawMonth(ArFrame ar)
    {
        RefreshMarks(ar);
        if (_toThisMonth)
        {
            ar.SetCalendarMonth(CalendarId, DateOnly.FromDateTime(DateTime.Now));
            _toThisMonth = false;
        }

        var selected = _selected;
        var marks = _marks;
        // Days before today dimmed, still clickable (2.0 review, round 4; ArsenalUI 1.3).
        if (ar.Calendar(CalendarId, ref selected, date => marks.TryGetValue(date, out var colours) ? colours : [], new CalendarOptions { DimPast = true }))
        {
            _selected = selected;
        }
    }

    /// <summary>One mark per event in its team's colour, by day, from the poll's list.</summary>
    private void RefreshMarks(ArFrame ar)
    {
        var calendar = _teams.Calendar;
        if (ReferenceEquals(calendar, _marksSource) && _marksTheme == ar.Style.Accent.Fill)
        {
            return;
        }

        _marksSource = calendar;
        _marksTheme = ar.Style.Accent.Fill;
        _marks = calendar
            .Where(o => o.Date is not null)
            .GroupBy(o => o.Date!, StringComparer.Ordinal)
            .Select(g => (Ok: DateOnly.TryParseExact(g.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day), Day: day, Events: g))
            .Where(x => x.Ok)
            .ToDictionary(x => x.Day, x => x.Events.OrderBy(o => o.Time, StringComparer.Ordinal).Select(o => TeamColor(ar, o.TeamId)).ToArray());
    }

    /// <summary>
    /// A team's colour, the library's series colour for its id, so events are attributable at a glance and a team
    /// keeps its colour from one month to the next. The attendance state is not told by this colour: the day's
    /// list shows it with a mark and words.
    /// </summary>
    private static uint TeamColor(ArFrame ar, long teamId) => ar.SeriesColor((int)((ulong)teamId % 8UL));

    /// <summary>
    /// What the marks mean, with the marks themselves: a dot in each team's colour as on the days, then the
    /// attendance marks of the day's list.
    /// </summary>
    private void DrawLegend(ArFrame ar)
    {
        var entries = _teams.Calendar
            .GroupBy(o => o.TeamId)
            .OrderBy(g => g.First().TeamName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new LegendEntry(LegendSymbol.Dot, g.First().TeamName ?? $"#{g.Key}", TeamColor(ar, g.Key)))
            .ToList();
        if (entries.Count == 0)
        {
            return;
        }

        entries.AddRange(TeamsPage.EventStatusLegend(_localizer));
        ar.Space();
        ar.Legend(entries);
    }

    private void DrawSelectedDay(ArFrame ar)
    {
        if (_selected is not { } date)
        {
            ar.Caption(T(LocKeys.TeamsCalendarPickDay));
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        var key = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ar.Heading(date.ToDateTime(TimeOnly.MinValue).ToString("D", Culture));

        var events = _teams.Calendar.Where(o => o.Date == key).OrderBy(o => o.Time).ToList();
        if (events.Count == 0)
        {
            ar.Caption(T(LocKeys.TeamsNoEvents));
            return;
        }

        var past = date < today;

        // The main window's content scrolls; the list draws no scroll region of its own.
        foreach (var teamGroup in events.GroupBy(o => o.TeamId).OrderBy(g => g.First().TeamName, StringComparer.OrdinalIgnoreCase))
        {
            // The team in its colour, as its dots on the days.
            var teamName = teamGroup.First().TeamName ?? $"#{teamGroup.Key}";
            ar.IconLabel(teamName, FontAwesomeIcon.Circle, color: TeamColor(ar, teamGroup.Key));

            foreach (var occ in teamGroup.OrderBy(o => o.Time))
            {
                ImGui.PushID($"ev_{occ.EventId}_{occ.Date}");
                DrawEvent(ar, occ, key, past);
                ImGui.PopID();
            }

            ar.Divider();
        }
    }

    /// <summary>
    /// One event of the day: its time and title, its attendance mark, whether it repeats and its website link on one
    /// line; the answer as on the events tab below it, the counts that are not zero beside it.
    /// </summary>
    private void DrawEvent(ArFrame ar, CalendarOccurrence occ, string key, bool past)
    {
        var signedOff = string.Equals(occ.OwnStatus, "no", StringComparison.OrdinalIgnoreCase);
        TeamsPage.EventText(ar, $"{TeamsPage.EventHours(occ)}  {occ.Title}", muted: past || signedOff, struck: signedOff);
        ImGui.SameLine();
        TeamsPage.EventStatusMark(ar, _localizer, occ);

        ImGui.SameLine();
        var kind = string.Equals(occ.Kind, "recurring", StringComparison.OrdinalIgnoreCase) ? LocKeys.TeamsRecurring : LocKeys.TeamsSingle;
        ar.RowText(T(kind), ar.Style.TextMuted);
        ar.GroupGap();
        if (ar.Link($"{T(LocKeys.TeamsOpenWeb)}##web", LinkKind.External))
        {
            _openApp($"/teams/{occ.TeamId}/termine?event={occ.EventId}&date={key}");
        }

        if (TeamsPage.RsvpChoice(ar, _localizer, occ, past) is { } answer && occ.Date is { } date)
        {
            SetRsvp(occ.TeamId, occ.EventId, date, answer);
        }

        ImGui.SameLine();
        TeamsPage.AttendCounts(ar, _localizer, occ, past);
    }

    private void SetRsvp(long teamId, long eventId, string date, string status)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var req = new AttendanceRequest { OccurrenceDate = date, Status = status };
                var res = await _teams.SetAttendanceAsync(teamId, eventId, req, CancellationToken.None).ConfigureAwait(false);
                _notify(res.IsSuccess ? T(LocKeys.TeamsSaved) : T(LocKeys.TeamsErrorGeneric), res.IsSuccess);
                if (res.IsSuccess)
                {
                    _teams.RequestPoll(force: true);
                    _waiting.Expire();
                }
            }
            catch (Exception ex)
            {
                _log.Error($"RSVP failed: {ex.GetType().Name}.");
                _notify(T(LocKeys.TeamsErrorGeneric), false);
            }
        });
    }
}
