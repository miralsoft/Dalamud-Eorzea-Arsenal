using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The goals page (server 1.5, <c>goals-progress</c>): the character's open goals with what is held and what
/// they still cost, the goals of its teams with its own state and the answers, the plan of what is missing
/// over all goals, and the goals done. Every number is the server's. Removing and sharing only where the
/// server takes them from a key.
/// </summary>
public sealed class GoalsPage : IMainPage, IDisposable
{
    private const float IconSize = 40f;
    private static readonly TimeSpan RefreshPause = TimeSpan.FromSeconds(5);

    private readonly Localizer _localizer;
    private readonly GoalsService _goals;
    private readonly Func<string?> _cidHash;
    private readonly Func<bool> _writeOffered;
    private readonly Func<string> _webAppBase;
    private readonly Action<string> _openLink;
    private readonly Func<int, uint> _iconId;
    private readonly Func<int, string> _gameItemName;
    private readonly ILog _log;
    private readonly Action _goalsChanged;
    private readonly Func<bool> _shareOffered;
    private readonly Func<bool> _clearOffered;
    private readonly GoalItemActions _goalActions;
    private readonly TeamGoalParts _teamGoals;
    private readonly CancellationTokenSource _cts = new();
    private volatile string? _message;
    private volatile bool _writing;
    private DateTime _refreshAgainAt;
    private readonly ScrolledNotice _said = new();
    private readonly ScrolledNotice _answerSaid = new();

    // The tab shown, by its text key: two of them come and go with their content, and a position would then mean another.
    private string _tabKey = LocKeys.GoalsOpenSection;

    /// <summary>Creates the page.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="goals">The goals service.</param>
    /// <param name="cidHash">The logged-in character's hash.</param>
    /// <param name="writeOffered">Whether the server takes goal changes from a key.</param>
    /// <param name="webAppBase">The website's base address.</param>
    /// <param name="openLink">Opens an http(s) address in the browser.</param>
    /// <param name="iconId">The game's icon of an item.</param>
    /// <param name="gameItemName">The game's name of an item.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="goalsChanged">Called when the goals changed here, so the tracked list follows.</param>
    /// <param name="shareOffered">Whether "share" is offered (<c>goals-share-from-plugin</c>).</param>
    /// <param name="clearOffered">Whether "remove done" is offered (<c>goals-clear-done</c>).</param>
    /// <param name="goalActions">The goal entries of a right-click.</param>
    public GoalsPage(
        Localizer localizer,
        GoalsService goals,
        Func<string?> cidHash,
        Func<bool> writeOffered,
        Func<string> webAppBase,
        Action<string> openLink,
        Func<int, uint> iconId,
        Func<int, string> gameItemName,
        ILog log,
        Action goalsChanged,
        Func<bool> shareOffered,
        Func<bool> clearOffered,
        GoalItemActions goalActions)
    {
        _localizer = localizer;
        _goals = goals;
        _cidHash = cidHash;
        _writeOffered = writeOffered;
        _webAppBase = webAppBase;
        _openLink = openLink;
        _iconId = iconId;
        _gameItemName = gameItemName;
        _log = log;
        _goalsChanged = goalsChanged;
        _shareOffered = shareOffered;
        _clearOffered = clearOffered;
        _goalActions = goalActions;
        _teamGoals = new TeamGoalParts(localizer, goals, webAppBase, openLink, log);
    }

    private string T(string key) => _localizer.Get(key);

    private string T(string key, params object[] args) => _localizer.Get(key, args);

    private bool German => _localizer.Language == Localizer.German;

    private string Language => German ? Localizer.German : Localizer.English;

    private CultureInfo Culture => German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");

    /// <summary>Shows a short message at the bottom of the main window.</summary>
    internal Action<string, ToastKind>? Toast { get; set; }

    /// <inheritdoc />
    public void OnShow()
    {
        // Opening the view is one of the two moments the contract names for reading the goals.
        _goals.Invalidate();
        _message = null;
        _teamGoals.Reset();
    }

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        var cid = _cidHash();
        if (string.IsNullOrEmpty(cid))
        {
            ar.EmptyState(T(LocKeys.GoalOpen), T(LocKeys.GoalsNotLoggedIn), FontAwesomeIcon.Bullseye);
            return;
        }

        if (_goals.NeedsRead(Language, cid) && !_goals.Loading)
        {
            var language = Language;
            _ = Task.Run(() => _goals.RefreshAsync(language, cid, _cts.Token));
        }

        DrawRefresh(ar);
        ImGui.SameLine();
        if (ar.Link(T(LocKeys.GoalsOpenWeb), LinkKind.External))
        {
            _openLink(_webAppBase() + GoalLinks.Path(null, German));
        }

        // Where the numbers come from is worth knowing once, not reading on every visit.
        ImGui.SameLine();
        ar.HelpMarker(T(LocKeys.GoalsHint));

        // Notices without a title: "Goals" above a notice on the goals page said nothing the page does not.
        _said.Show(_message, ToastKind.Info, Toast);
        if (_message is { } message)
        {
            ar.Callout(message, CalloutKind.Info);
        }

        _answerSaid.Show(_teamGoals.Message, ToastKind.Warning, Toast);
        if (_teamGoals.Message is { } answerMessage)
        {
            ar.Callout(answerMessage, CalloutKind.Info);
        }

        if (_goals.LastError is { } error && !_goals.Loading)
        {
            ar.Callout(error.Kind == ApiErrorKind.NotFound ? T(LocKeys.GoalsNotSynced) : T(LocKeys.GoalsError, Code(error)), CalloutKind.Error);
        }

        var mine = _goals.Mine;
        if (mine is null)
        {
            if (_goals.LastError is null)
            {
                ar.Caption(T(LocKeys.GoalsLoading));
                ar.Skeleton(4);
            }

            return;
        }

        if (mine.Goals.Count == 0 && mine.TeamGoals.Count == 0)
        {
            ar.EmptyState(T(LocKeys.GoalOpen), T(LocKeys.GoalsNone), FontAwesomeIcon.Bullseye);
            return;
        }

        // The tabs the data has: "from your teams" and "plan" only when there is something in them.
        var tabs = new List<(string Key, Action<ArFrame> Draw)>
        {
            (LocKeys.GoalsOpenSection, a => DrawOpen(a, mine, cid)),
        };
        if (mine.TeamGoals.Count > 0)
        {
            tabs.Add((LocKeys.GoalsFromTeamsSection, a => DrawFromTeams(a, mine)));
        }

        if (mine.Plan.Count > 0)
        {
            tabs.Add((LocKeys.GoalsPlanSection, a => DrawPlan(a, mine)));
        }

        tabs.Add((LocKeys.GoalsDoneSection, a => DrawDone(a, mine, cid)));

        ar.Gap();
        var tab = Math.Max(0, tabs.FindIndex(t => t.Key == _tabKey));
        var picked = ar.Tabs("##goalTabs", ref tab, [.. tabs.Select(t => T(t.Key))]);
        _tabKey = tabs[tab].Key;
        if (picked)
        {
            // What the last action did belongs to the tab it was done on: "Goal removed: ..." stood over the team goal
            // of the same item otherwise.
            _message = null;
            _teamGoals.Reset();
        }

        ar.Gap();
        tabs[tab].Draw(ar);
    }

    /// <summary>
    /// "Aktualisieren": reads the goals again, and the tracked list with them, for a goal changed on the website
    /// meanwhile. Greyed while reading and for a few seconds after a press, so a held click stays one read.
    /// </summary>
    private void DrawRefresh(ArFrame ar)
    {
        var now = DateTime.UtcNow;
        if (ar.Button(T(LocKeys.TeamsRefresh), ButtonKind.Tonal, enabled: !_goals.Loading && now >= _refreshAgainAt))
        {
            _refreshAgainAt = now + RefreshPause;
            _message = null;
            _goals.Invalidate();
            _teamGoals.Reset();
            _goalsChanged();
        }
    }

    private void DrawOpen(ArFrame ar, MyGoals mine, string cid)
    {
        var open = mine.Goals.Where(g => g.Done is null).ToList();
        if (open.Count == 0)
        {
            ar.EmptyState(T(LocKeys.GoalsOpenSection), T(LocKeys.GoalsNoneOpen), FontAwesomeIcon.Bullseye);
            return;
        }

        foreach (var goal in open)
        {
            ImGui.PushID($"open{goal.Id}");
            using (ar.Card())
            {
                DrawIcon(ar, goal.Item?.Id ?? 0);
                ImGui.SameLine();
                ImGui.BeginGroup();
                // Ingredient right-aligns its count on the item width; beside the icon that is narrower than the card.
                ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X);

                // What it is, then where it stands, then what it costs, then whom it is shown to, and the actions
                // last: the same order on every kind of goal, so an item to learn and an item to collect read alike.
                DrawItemLink(ar, goal.Item?.Name, goal.Item?.Id ?? 0);

                // An item to learn is a goal to learn it or to collect it (to sell); anything else is always
                // collected, so it needs no word for it.
                var collect = string.Equals(goal.Purpose, GoalPurposes.Collect, StringComparison.Ordinal);
                if (goal.Learnable)
                {
                    ar.Caption(T(collect ? LocKeys.GoalPurposeCollect : LocKeys.GoalPurposeLearn));
                }

                if (goal.AlsoTeam.Count > 0)
                {
                    ar.Caption(T(LocKeys.GoalAlsoTeam, string.Join(", ", goal.AlsoTeam)));
                }

                // An exchange item: what it is exchanged for, as the server names it.
                if (GoalBuysText.Line(goal.Buys, _localizer) is { } buys)
                {
                    ar.Caption(buys);
                }

                DrawOpenState(ar, goal, goal.Learnable && !collect);

                foreach (var cost in goal.Progress?.Cost ?? [])
                {
                    DrawCost(ar, cost);
                }

                // Nothing to pay: where the item comes from, as the server says it (goals-source).
                _teamGoals.DrawSource(ar, GoalSourceRules.ForOwn(goal));
                DrawShareState(ar, goal, mine);
                DrawActions(ar, goal, mine, cid);
                ImGui.PopItemWidth();
                ImGui.EndGroup();
            }

            ImGui.PopID();
            ar.Gap();
        }
    }

    /// <summary>
    /// Where an open goal stands, always one line: held but not used, not learned yet, how many of how many as a
    /// bar with the count beside it, how many, or not held yet. A goal never shows nothing at all, whatever its kind.
    /// </summary>
    private void DrawOpenState(ArFrame ar, Goal goal, bool toLearn)
    {
        if (goal.Unused)
        {
            ar.Badge(T(LocKeys.GoalUnused), BadgeState.Ok, compact: true);
        }
        else if (toLearn)
        {
            ar.Paragraph(T(LocKeys.GoalNotLearned), ar.Style.Text);
        }
        else if (goal.Qty > 1)
        {
            // Have against need, the have capped at the need like every count of this kind; the value column is
            // reserved for the full count, so the bar does not jump as the count grows.
            var held = Math.Clamp(goal.Held, 0, goal.Qty);
            ar.ProgressBar(
                held / (float)goal.Qty,
                T(LocKeys.BisCountOf, Number(held), Number(goal.Qty)),
                T(LocKeys.BisCountOf, Number(goal.Qty), Number(goal.Qty)));
        }
        else if (goal.Held > 0)
        {
            ar.Paragraph(T(LocKeys.GoalHeld, Number(goal.Held)), ar.Style.Text);
        }
        else
        {
            ar.Paragraph(T(LocKeys.GoalNotHeld), ar.Style.Text);
        }
    }

    /// <summary>
    /// Whether and with which teams an own goal is shared, said on the card where the player has teams at all.
    /// A team the answer names but the list does not know is left unsaid rather than reported as "not shared".
    /// </summary>
    private void DrawShareState(ArFrame ar, Goal goal, MyGoals mine)
    {
        if (mine.MyTeams.Count == 0)
        {
            return;
        }

        var names = goal.Teams
            .Select(id => mine.MyTeams.FirstOrDefault(t => t.Id == id)?.Name)
            .Where(name => !string.IsNullOrEmpty(name))
            .ToList();
        if (names.Count > 0)
        {
            ar.IconLabel(T(LocKeys.GoalInTeams, string.Join(", ", names)), FontAwesomeIcon.Users);
        }
        else if (goal.Teams.Count == 0)
        {
            ar.IconLabel(T(LocKeys.GoalNotShared), FontAwesomeIcon.EyeSlash, color: ar.Style.TextMuted);
        }
    }

    /// <summary>A card's actions as one row of buttons: "Teilen" where offered, then "Ziel entfernen".</summary>
    private void DrawActions(ArFrame ar, Goal goal, MyGoals? mine, string cid)
    {
        var shared = mine is not null && DrawShare(ar, goal, mine, cid);
        DrawRemove(ar, goal, cid, sameLine: shared);
    }

    /// <summary>
    /// "Aus deinen Teams": the open goals of the character's teams with its own state, the costs while it is open,
    /// and the answers. Every number is the server's; an answer makes the goals read again.
    /// </summary>
    private void DrawFromTeams(ArFrame ar, MyGoals mine)
    {
        foreach (var goal in mine.TeamGoals)
        {
            var teamId = goal.Team?.Id ?? 0;
            var itemId = goal.Item?.Id ?? 0;
            ImGui.PushID(string.Create(CultureInfo.InvariantCulture, $"team{teamId}|{goal.Id}"));
            using (ar.Card())
            {
                DrawIcon(ar, itemId);
                ImGui.SameLine();
                ImGui.BeginGroup();
                // Ingredient right-aligns its count on the item width; beside the icon that is narrower than the card.
                ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X);
                DrawItemLink(ar, goal.Item?.Name, itemId);
                ar.Caption(T(LocKeys.GoalTeamOf, goal.Team?.Name ?? string.Empty));
                if (goal.ToCollect)
                {
                    ar.Caption(goal.Qty > 1 ? $"{T(LocKeys.GoalPurposeCollect)} · {Number(goal.Qty)}" : T(LocKeys.GoalPurposeCollect));
                }
                else if (goal.Kind is null && goal.Qty > 1)
                {
                    ar.Caption(T(LocKeys.TeamGoalQty, Number(goal.Qty)));
                }

                _teamGoals.DrawWhere(ar, goal);
                _teamGoals.DrawSource(ar, GoalSourceRules.ForTeam(goal));

                // The character is the reader's own: it may always answer for it.
                if (goal.Participants.FirstOrDefault() is { } me)
                {
                    _teamGoals.DrawState(ar, me);
                    _teamGoals.DrawAnswers(ar, teamId, goal, me, mayAnswer: true, Name(goal.Item?.Name, itemId), _ => { });
                    if (string.Equals(me.State, TeamGoalStates.Open, StringComparison.Ordinal))
                    {
                        foreach (var cost in me.Progress?.Cost ?? [])
                        {
                            DrawCost(ar, cost);
                        }
                    }
                }

                ImGui.PopItemWidth();
                ImGui.EndGroup();
            }

            ImGui.PopID();
            ar.Gap();
        }
    }

    /// <summary>
    /// One cost: its icon, name and "have / need" with a tick when enough and a clock when not, and what is
    /// missing as the server says it. A right-click offers the goal entries.
    /// </summary>
    private void DrawCost(ArFrame ar, GoalCost cost)
    {
        ar.Ingredient(Icon(cost.Id), Name(cost.Name, cost.Id), Clamp(cost.Have), Clamp(cost.Need));
        _goalActions.DrawContextPopup(ar, cost.Id, string.Create(CultureInfo.InvariantCulture, $"##goalcost{cost.Id}"));
    }

    /// <summary>
    /// The plan: every item still needed over all open goals, one card each like the goals themselves, with
    /// the goals it is needed for written out in a line of its own.
    /// </summary>
    private void DrawPlan(ArFrame ar, MyGoals mine)
    {
        foreach (var row in mine.Plan)
        {
            ImGui.PushID($"plan{row.Id}");
            using (ar.Card())
            {
                // Ingredient right-aligns its count on the item width, which inside a card is the card's.
                ImGui.PushItemWidth(ImGui.GetContentRegionAvail().X);
                ar.Ingredient(Icon(row.Id), Name(row.Name, row.Id), Clamp(row.Have), Clamp(row.Need));
                _goalActions.DrawContextPopup(ar, row.Id, "##planitem");

                DrawNeededFor(ar, row.Goals, mine);

                ImGui.PopItemWidth();
            }

            ImGui.PopID();
            ar.Gap();
        }
    }

    /// <summary>
    /// The goals a row of the plan serves, one small line each with its item's icon (2.0 review, round 4): written
    /// out in one line they were hard to tell apart. The server names them; the icon comes from the own or
    /// team goal of that name, and a name with no such goal stands without one.
    /// </summary>
    private void DrawNeededFor(ArFrame ar, List<string> names, MyGoals mine)
    {
        if (names.Count == 0)
        {
            return;
        }

        ar.Space();
        ar.Caption(T(LocKeys.GoalForGoals));
        foreach (var name in names)
        {
            var itemId = GoalPlanNames.ItemId(mine, name, Name);
            if (Icon(itemId) is > 0 and var icon)
            {
                ar.IconLabel(name, gameIcon: icon);
            }
            else
            {
                ar.RowText(name);
            }
        }
    }

    private void DrawDone(ArFrame ar, MyGoals mine, string cid)
    {
        var done = mine.Goals.Where(g => g.Done is not null).ToList();
        if (done.Count == 0)
        {
            ar.EmptyState(T(LocKeys.GoalsDoneSection), T(LocKeys.GoalsNoneDone), FontAwesomeIcon.CheckCircle);
            return;
        }

        // Cards like the open goals: icon, name, how it got done, and the one action.
        foreach (var goal in done)
        {
            ImGui.PushID($"done{goal.Id}");
            using (ar.Card())
            {
                DrawIcon(ar, goal.Item?.Id ?? 0);
                ImGui.SameLine();
                ImGui.BeginGroup();
                DrawItemLink(ar, goal.Item?.Name, goal.Item?.Id ?? 0);
                var why = goal.Done?.By switch
                {
                    "hand" => T(LocKeys.GoalDoneHand),
                    "learned" => T(LocKeys.GoalDoneLearned),
                    "held" => T(LocKeys.GoalDoneHeld),
                    _ => string.Empty,
                };
                var at = goal.Done?.At is { Length: >= 10 } stamp ? Day(stamp) : string.Empty;
                var line = why.Length > 0 && at.Length > 0 ? $"{why}  ·  {at}" : why + at;
                if (line.Length > 0)
                {
                    ar.Badge(line, BadgeState.Ok, compact: true);
                }

                DrawActions(ar, goal, mine: null, cid);
                ImGui.EndGroup();
            }

            ImGui.PopID();
            ar.Gap();
        }

        DrawClearDone(ar, done.Count, cid);
    }

    /// <summary>
    /// "Erledigte entfernen" (<c>goals-clear-done</c>): a question names how many go and that it cannot be undone;
    /// only "remove" sends. Open goals stay, and "done" is the server's. A quiet button under the list, and only
    /// where it does more than the card's own "Ziel entfernen": for one done goal that button is right there.
    /// </summary>
    private void DrawClearDone(ArFrame ar, int doneCount, string cid)
    {
        if (!_clearOffered() || (doneCount < 2 && _writeOffered()))
        {
            return;
        }

        if (ar.Button(T(LocKeys.GoalsClearDone), ButtonKind.Tonal, enabled: !_writing))
        {
            ar.OpenConfirm("##clearDone");
        }

        var ask = doneCount == 1 ? T(LocKeys.GoalsClearDoneAskOne) : T(LocKeys.GoalsClearDoneAskMany, doneCount.ToString("N0", Culture));
        // The dialog's own button pair (quiet cancel, filled remove); its remove is greyed while a change is sent.
        if (ar.ConfirmDialog("##clearDone", T(LocKeys.GoalsClearDone), ask, T(LocKeys.GoalsClearDoneYes), destructive: true, confirmEnabled: !_writing) == ConfirmResult.Confirmed && !_writing)
        {
            ClearDone(cid);
        }
    }

    private void ClearDone(string cid)
    {
        _writing = true;
        _message = null;
        var language = Language;
        _ = Task.Run(async () =>
        {
            try
            {
                var (error, removed) = await _goals.ClearDoneAsync(language, cid, _cts.Token).ConfigureAwait(false);
                _message = error switch
                {
                    null when removed == 1 => T(LocKeys.GoalsClearedOne),
                    null when removed > 1 => T(LocKeys.GoalsClearedMany, removed.ToString("N0", Culture)),
                    null => T(LocKeys.GoalsClearedNone),
                    { Kind: ApiErrorKind.NotFound } => T(LocKeys.GoalNeedsSync),
                    { Kind: ApiErrorKind.RateLimited } => T(LocKeys.GoalBusy),
                    _ => T(LocKeys.GoalFailed, error.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? error.Kind.ToString()),
                };
                if (error is null && removed > 0)
                {
                    // The tracked list follows the goals.
                    _goalsChanged();
                }
            }
            catch (OperationCanceledException)
            {
                // closing down
            }
            catch (Exception ex)
            {
                _log.Error($"Clearing done goals failed: {ex.GetType().Name}.");
            }
            finally
            {
                _writing = false;
            }
        });
    }

    /// <summary>
    /// An item's name as the library's link (icon, underline, hand) to its page on the website, at what the
    /// character holds of it; plain text where there is no item to open.
    /// </summary>
    private void DrawItemLink(ArFrame ar, string? name, long itemId)
    {
        if (itemId <= 0)
        {
            ar.Paragraph(Name(name, itemId), ar.Style.Title);
            return;
        }

        var id = itemId.ToString(CultureInfo.InvariantCulture);
        if (ar.Link($"{Name(name, itemId)}##goalitem{id}", LinkKind.External))
        {
            _openLink($"{_webAppBase()}/item/{id}#besitz");
        }

        // A right-click offers the goal entries, as the game's context menu does.
        _goalActions.DrawContextPopup(ar, itemId, string.Create(CultureInfo.InvariantCulture, $"##goalitem{itemId}"));
    }

    /// <summary>
    /// "Ziel entfernen", a button that asks with a second click and keeps its size while it asks, so nothing beside
    /// it moves; only where the server takes it from a key. Greyed, not hidden, while a change is sent.
    /// </summary>
    private void DrawRemove(ArFrame ar, Goal goal, string cid, bool sameLine)
    {
        if (!_writeOffered())
        {
            return;
        }

        if (sameLine)
        {
            ImGui.SameLine();
        }

        if (ar.ArmButton(T(LocKeys.GoalMenuRemove), !_writing, 4f, ButtonKind.Tonal) && !_writing)
        {
            Remove(goal, cid);
        }
    }

    /// <summary>
    /// "Teilen" (<c>goals-share-from-plugin</c>): the player's teams, ticked where the goal is shown; a tick or
    /// untick sends the whole list at once. Nobody is told; the team sees it under what members share.
    /// </summary>
    /// <returns>Whether the button was drawn, so the next action goes beside it.</returns>
    private bool DrawShare(ArFrame ar, Goal goal, MyGoals mine, string cid)
    {
        if (!_shareOffered() || mine.MyTeams.Count == 0)
        {
            return false;
        }

        ar.Button(T(LocKeys.GoalShare), ButtonKind.Tonal, enabled: !_writing);
        if (!ar.BeginPopover("##goalShare"))
        {
            return true;
        }

        ar.Caption(T(LocKeys.GoalShareTitle));
        foreach (var (team, shared) in GoalsService.ShareChoices(goal, mine))
        {
            var ticked = shared;
            if (ar.Checkbox(string.Create(CultureInfo.InvariantCulture, $"{team.Name}##share{team.Id}"), ref ticked) && !_writing)
            {
                Share(goal, GoalsService.SharedWith(goal, mine, team.Id, ticked), mine, cid);
            }
        }

        ar.EndPopover();
        return true;
    }

    private void Share(Goal goal, IReadOnlyList<long> teamIds, MyGoals mine, string cid)
    {
        _writing = true;
        _message = null;
        var language = Language;
        var name = Name(goal.Item?.Name, goal.Item?.Id ?? 0);
        var names = teamIds
            .Select(id => mine.MyTeams.FirstOrDefault(t => t.Id == id)?.Name)
            .Where(n => !string.IsNullOrEmpty(n))
            .ToList();
        _ = Task.Run(async () =>
        {
            try
            {
                var error = await _goals.ShareAsync(goal.Id, teamIds, language, cid, _cts.Token).ConfigureAwait(false);
                _message = error switch
                {
                    null when names.Count > 0 => T(LocKeys.GoalSharedWith, name, string.Join(", ", names)),
                    null => T(LocKeys.GoalSharedNone, name),
                    { Kind: ApiErrorKind.NotFound } => T(LocKeys.GoalShareNotFound),
                    _ => GoalMessages.Describe(_localizer, error, name),
                };

                // A team left or a goal removed elsewhere: what is shown is out of date, read it again.
                if (error is { Kind: ApiErrorKind.NotFound })
                {
                    _goals.Invalidate();
                }
            }
            catch (OperationCanceledException)
            {
                // closing down
            }
            catch (Exception ex)
            {
                _log.Error($"Goal share failed: {ex.GetType().Name}.");
            }
            finally
            {
                _writing = false;
            }
        });
    }

    private void Remove(Goal goal, string cid)
    {
        _writing = true;
        _message = null;
        var language = Language;
        var name = Name(goal.Item?.Name, goal.Item?.Id ?? 0);
        _ = Task.Run(async () =>
        {
            try
            {
                var error = await _goals.RemoveAsync(goal.Id, language, cid, _cts.Token).ConfigureAwait(false);
                _message = error is null ? T(LocKeys.GoalRemoved, name) : GoalMessages.Describe(_localizer, error, name);
                if (error is null)
                {
                    _goalsChanged();
                }
            }
            catch (OperationCanceledException)
            {
                // closing down
            }
            catch (Exception ex)
            {
                _log.Error($"Goal remove failed: {ex.GetType().Name}.");
            }
            finally
            {
                _writing = false;
            }
        });
    }

    private void DrawIcon(ArFrame ar, long itemId, float size = IconSize)
    {
        var icon = Icon(itemId);
        if (icon == 0)
        {
            ImGui.Dummy(new System.Numerics.Vector2(ar.Px(size)));
            return;
        }

        ar.GameIcon(icon, size);
    }

    private uint Icon(long itemId) => itemId > 0 ? _iconId((int)itemId) : 0;

    private static int Clamp(long value) => (int)Math.Clamp(value, 0, int.MaxValue);

    /// <summary>The server's name, or the game's where the server sends none (<c>#&lt;id&gt;</c>).</summary>
    private string Name(string? name, long itemId) =>
        !string.IsNullOrEmpty(name) && !name.StartsWith('#') ? name : itemId > 0 ? _gameItemName((int)itemId) : string.Empty;

    private string Number(long value) => value.ToString("N0", Culture);

    private string Day(string stamp) =>
        DateTime.TryParseExact(stamp[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day.ToString(German ? "dd.MM.yyyy" : "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : stamp[..10];

    private static string Code(ApiError error) =>
        error.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? error.Kind.ToString();

    /// <inheritdoc />
    public void Dispose()
    {
        _teamGoals.Dispose();
        _cts.Cancel();
        _cts.Dispose();
    }
}
