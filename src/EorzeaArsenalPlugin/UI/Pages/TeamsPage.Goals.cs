using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Utility;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The team's goals tab: the goals of the team (<c>team-goals</c>, <c>contract-team-goals.md</c>), each with its item,
/// the first way's costs, where it comes from and "Noch gebraucht: 3 von 8", then every character with its state and
/// the answers the reader may give; reached, closed and goals nobody counts for are folded below. Then what members
/// show the team of their own goals. Every state and number is the server's; an answer's reply is the team's goals
/// as they are now and replaces what was read.
/// </summary>
public sealed partial class TeamsPage
{
    private const float GoalIconSize = 32f;

    /// <summary>
    /// The team's goals tab: on a server with goals of a team (<c>team-goals</c>) first those, with every
    /// character's state and the answers, then what members show the team of their own goals.
    /// </summary>
    private void DrawGoals(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        // The main window's content scrolls; the tab draws no scroll region of its own.
        var language = _localizer.Language == Localizer.German ? Localizer.German : Localizer.English;
        var teamGoals = _hasFeature(FeatureNames.TeamGoals);
        if (teamGoals)
        {
            ar.Heading(T(LocKeys.TeamGoalsSection));
            DrawTeamGoalBoard(ar, team, language);
            ar.Gap();
        }

        DrawSharedGoals(ar, team, language, teamGoals);
    }

    // --- The goals of the team ----------------------------------------------------------------------

    private static string BoardKey(long teamId, string language) => $"{teamId.ToString(CultureInfo.InvariantCulture)}|{language}";

    /// <summary>Takes the goals a write answered with, unless another team is shown by now.</summary>
    private void KeepBoard(long teamId, string language, TeamGoalBoard board)
    {
        if (_teamGoalsSlot.LoadedKey == BoardKey(teamId, language))
        {
            _teamGoalsSlot.Value = new TeamGoalsResponse { Data = board };
        }
    }

    private void DrawTeamGoalBoard(ArFrame ar, TeamSummary team, string language)
    {
        // Written elsewhere: read again, keeping what is shown until the new answer is there.
        if (_teamGoalsChanged)
        {
            _teamGoalsChanged = false;
            _teamGoalsSlot.Reset();
        }

        var key = BoardKey(team.Id, language);
        Ensure(_teamGoalsSlot, key, ct => _goals.ReadTeamGoalsAsync(team.Id, language, ct));

        // While another team's goals are read, the ones held are still the last team's: an answer to them would go to
        // the wrong team.
        if (_teamGoalsSlot.Loading && (_teamGoalsSlot.Value is null || _teamGoalsSlot.LoadedKey != key))
        {
            Loading(ar);
            return;
        }

        if (_teamGoalsSlot.Error is { } err)
        {
            Error(ar, err);
            return;
        }

        if (_teamGoalsSlot.Value?.Data is not { } board)
        {
            return;
        }

        if (_teamGoalWidgets.Message is { } message)
        {
            ar.Callout(T(LocKeys.TeamGoalsSection), message, CalloutKind.Warning);
        }

        if (_boardMessage is { } boardMessage)
        {
            ar.Callout(T(LocKeys.TeamGoalsSection), boardMessage, _boardMessageGood ? CalloutKind.Success : CalloutKind.Warning);
        }

        var open = board.Goals.Where(g => !g.Closed && !g.Reached && g.Counted > 0).ToList();
        var folded = board.Goals.Where(g => g.Closed || g.Reached || g.Counted == 0).ToList();
        if (open.Count == 0 && folded.Count == 0)
        {
            ar.Caption(T(LocKeys.TeamGoalsNoneSet));
            return;
        }

        var own = _ownCharacters();
        var ownUsers = TeamGoalRules.OwnUsers(board.Goals, own);
        foreach (var goal in open)
        {
            DrawTeamGoal(ar, team, board, goal, own, ownUsers, language);
        }

        // How many lie folded, as the library's small count right after the title.
        if (folded.Count > 0 && ar.Section(T(LocKeys.TeamGoalReachedSection), defaultOpen: false, badge: folded.Count.ToString(CultureInfo.InvariantCulture)))
        {
            foreach (var goal in folded)
            {
                DrawTeamGoal(ar, team, board, goal, own, ownUsers, language);
            }
        }
    }

    private void DrawTeamGoal(ArFrame ar, TeamSummary team, TeamGoalBoard board, TeamGoal goal, IReadOnlySet<long> own, IReadOnlySet<long> ownUsers, string language)
    {
        var teamId = team.Id;
        var culture = German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");
        var itemId = goal.Item?.Id ?? 0;
        var name = GoalItemName(goal.Item?.Name, itemId);
        ImGui.PushID(string.Create(CultureInfo.InvariantCulture, $"teamgoal{goal.Id}"));
        using (ar.Card())
        {
            DrawGoalIcon(ar, itemId);
            ImGui.SameLine();
            ImGui.BeginGroup();
            DrawGoalItemLink(ar, name, itemId);

            if (goal.ToCollect)
            {
                ar.Caption(goal.Qty > 1 ? $"{T(LocKeys.GoalPurposeCollect)} · {goal.Qty.ToString("N0", culture)}" : T(LocKeys.GoalPurposeCollect));
            }
            else if (goal.Kind is null && goal.Qty > 1)
            {
                ar.Caption(_localizer.Get(LocKeys.TeamGoalQty, goal.Qty.ToString("N0", culture)));
            }

            // "Menge ändern" (team-goals-qty): an open goal to collect on something collected in numbers, for a reader
            // who may manage the team's goals. A link with its icon rather than a text button: the button's padding
            // set it further in than the lines around it (2.0 review, round 2). While a write is on its way a click
            // does nothing.
            if (_hasFeature(FeatureNames.TeamGoalsQty) && TeamGoalRules.MayChangeQty(goal, board.MayManage, itemId > 0 && _countedInNumbers((uint)itemId)))
            {
                if (ar.Link($"{T(LocKeys.TeamGoalQtyChange)}##qty", FontAwesomeIcon.Edit) && !_boardWriting)
                {
                    _quantity.AskTeamChange(name, team.Name ?? string.Empty, goal.Qty, quantity => ChangeTeamGoalQty(teamId, goal.Id, (int)quantity, name, language));
                }
            }

            if (goal.Closed)
            {
                ar.Badge(T(LocKeys.TeamGoalClosed), BadgeState.Neutral, compact: true);
            }
            else if (goal.Reached)
            {
                ar.Badge(T(LocKeys.TeamGoalReached), BadgeState.Ok, compact: true);
            }
            else if (goal.Counted == 0)
            {
                ar.Badge(T(LocKeys.TeamGoalNobody), BadgeState.Neutral, compact: true);
            }
            else
            {
                ar.Badge(_localizer.Get(LocKeys.TeamGoalNeeded, goal.Needed.ToString(culture), goal.Counted.ToString(culture)), BadgeState.Wait, compact: true);
            }

            if (goal.Way is { Cost.Count: > 0 } way)
            {
                var costs = string.Join(", ", way.Cost.Select(c => $"{c.Count.ToString("N0", culture)} {GoalItemName(c.Name, c.Id)}"));
                ar.Paragraph(_localizer.Get(LocKeys.TeamGoalCost, costs), ar.Style.TextMuted);
            }

            _teamGoalWidgets.DrawWhere(ar, goal);
            _teamGoalWidgets.DrawSource(ar, GoalSourceRules.ForTeam(goal));
            ImGui.EndGroup();

            if (goal.Participants.Count > 0)
            {
                ar.Gap();
                DrawTeamGoalParticipants(ar, teamId, board, goal, own, ownUsers, name, culture, language);
            }
        }

        ImGui.PopID();
        ar.Gap();
    }

    /// <summary>
    /// Every character of a goal as a row of a table, as on the line-up: the character, its state, what it holds,
    /// and the answers the reader may give in one column of equal buttons (2.0 review). The answer column only
    /// where somebody may be answered for.
    /// </summary>
    private void DrawTeamGoalParticipants(
        ArFrame ar,
        long teamId,
        TeamGoalBoard board,
        TeamGoal goal,
        IReadOnlySet<long> own,
        IReadOnlySet<long> ownUsers,
        string itemName,
        CultureInfo culture,
        string language)
    {
        var answerable = goal.Participants
            .Select(p => (Participant: p, Answers: TeamGoalRules.Answers(goal, p, TeamGoalRules.MayAnswer(p, board.MayManage, own, ownUsers)).Count > 0))
            .ToList();
        var actions = answerable.Exists(a => a.Answers);
        var columns = new List<TableColumn>(4)
        {
            new(T(LocKeys.TeamsLineupColName), 1.4f) { Sortable = false },
            new(T(LocKeys.TeamsLineupColStatus)) { Sortable = false, Fit = true },
            new(T(LocKeys.TeamGoalColProgress), 1.6f) { Sortable = false },
        };
        if (actions)
        {
            columns.Add(new(T(LocKeys.TeamGoalColActions), 1.9f) { Sortable = false });
        }

        var sort = -1;
        var ascending = true;
        using var table = ar.Table("##participants", columns, ref sort, ref ascending);
        foreach (var (participant, mayBeAnswered) in answerable)
        {
            table.Row();
            table.Cell(Who(participant.Name, participant.Member));
            var (text, state, by) = _teamGoalWidgets.StateOf(participant);
            table.CellBadge(text, state);
            ProgressCell(ar, table, goal, participant, by, culture);

            if (!actions)
            {
                continue;
            }

            if (!mayBeAnswered)
            {
                table.Cell(string.Empty);
                continue;
            }

            using (table.CellContent())
            {
                _teamGoalWidgets.DrawAnswers(ar, teamId, goal, participant, mayAnswer: true, itemName, answered => OnAnswered(teamId, language, answered), sameLine: false);
            }
        }
    }

    /// <summary>The reply to an answer is the team's goals as they are now: shown at once, no second read.</summary>
    private void OnAnswered(long teamId, string language, TeamGoalBoard? answered)
    {
        if (answered is not null)
        {
            KeepBoard(teamId, language, answered);
        }
        else
        {
            _teamGoalsSlot.Reset();
        }
    }

    /// <summary>
    /// What a character holds while the goal is open (or a lock where it keeps the numbers to itself), and who
    /// gave an answer once there is one.
    /// </summary>
    private void ProgressCell(ArFrame ar, TableScope table, TeamGoal goal, TeamGoalParticipant participant, string? by, CultureInfo culture)
    {
        var parts = new List<string>();
        var hidden = false;
        if (string.Equals(participant.State, TeamGoalStates.Open, StringComparison.Ordinal))
        {
            if (goal.Qty > 1 && participant.Held is { } held)
            {
                parts.Add(_localizer.Get(LocKeys.GoalHeldOf, held.ToString("N0", culture), goal.Qty.ToString("N0", culture)));
            }

            foreach (var cost in participant.Progress?.Cost ?? [])
            {
                parts.Add($"{CountsText.Of(cost.Have, cost.Need, _localizer)} {GoalItemName(cost.Name, cost.Id)}");
            }

            hidden = participant.CountsHidden;
        }

        if (by is not null)
        {
            parts.Add(by);
        }

        CountsCell(ar, table, parts, hidden);
    }

    /// <summary>A cell of counts: the text, a lock beside it where some are hidden, or the lock alone.</summary>
    private void CountsCell(ArFrame ar, TableScope table, List<string> parts, bool hidden)
    {
        if (!hidden)
        {
            table.CellMuted(string.Join(" · ", parts));
            return;
        }

        if (parts.Count == 0)
        {
            table.CellIcon(FontAwesomeIcon.Lock, T(LocKeys.TeamGoalHidden));
            return;
        }

        using (table.CellContent())
        {
            ar.RowText(string.Join(" · ", parts), ar.Style.TextMuted);
            ImGui.SameLine();
            _teamGoalWidgets.DrawHidden(ar);
        }
    }

    /// <summary>"Name (Player)", or the name alone where the two are the same.</summary>
    private static string Who(string? name, string? member) =>
        string.IsNullOrEmpty(member) || member == name ? name ?? string.Empty : $"{name} ({member})";

    /// <summary>
    /// Sends the new quantity of a goal (off the UI thread). The reply is the team's goals worked out for it and
    /// replaces what is shown; a 409 or 403 makes the board read again, as for an answer.
    /// </summary>
    private void ChangeTeamGoalQty(long teamId, long goalId, int quantity, string itemName, string language)
    {
        _boardWriting = true;
        _boardMessage = null;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _goals.SetTeamGoalQtyAsync(teamId, goalId, quantity, language, _boardCts.Token).ConfigureAwait(false);
                if (result.IsSuccess)
                {
                    // The good news as a toast (2.0 review, round 4); a refusal stays on the board.
                    var culture = German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");
                    Notify(_localizer.Get(LocKeys.TeamGoalQtyChanged, itemName, Math.Clamp(quantity, 1, TeamGoalLimits.MaxQty).ToString("N0", culture)), true);
                    if (result.Value?.Data is { } board)
                    {
                        KeepBoard(teamId, language, board);
                    }
                }
                else
                {
                    _boardMessageGood = false;
                    _boardMessage = result.Error?.Kind == ApiErrorKind.Conflict
                        ? T(LocKeys.TeamGoalQtyConflict)
                        : TeamGoalMessages.Describe(_localizer, result.Error, itemName);
                }
            }
            catch (OperationCanceledException)
            {
                // closing down
            }
            catch (Exception ex)
            {
                _log.Error($"Team goal quantity failed: {ex.GetType().Name}.");
            }
            finally
            {
                _boardWriting = false;
            }
        });
    }

    // --- What members share --------------------------------------------------------------------------

    /// <summary>
    /// The goals the team's members share (server 1.5): per item its first way's costs, then each member who
    /// wants it with what is done or what they hold of each cost, as a table like the team goals above. Read
    /// only; every number is the server's. A number the member keeps to themselves shows a lock, never a 0.
    /// </summary>
    /// <remarks>
    /// An item that is an open goal of the team already is left out here: the team goal above lists the same
    /// people with the same numbers, and the second card repeated it (2.0 review).
    /// </remarks>
    private void DrawSharedGoals(ArFrame ar, TeamSummary team, string language, bool withHeading)
    {
        Ensure(_goalsSlot, $"{team.Id.ToString(CultureInfo.InvariantCulture)}|{language}", ct => _teams.GetSharedGoalsAsync(team.Id, language, ct));
        if (_goalsSlot.Loading)
        {
            Heading();
            Loading(ar);
            return;
        }

        if (_goalsSlot.Error is { } err)
        {
            Heading();
            Error(ar, err);
            return;
        }

        if (_goalsSlot.Value?.Data is not { } goals)
        {
            return;
        }

        if (goals.Items.Count == 0)
        {
            Heading();
            ar.EmptyState(T(LocKeys.SharedGoalsSection), T(LocKeys.TeamGoalsNone), FontAwesomeIcon.Bullseye);
            return;
        }

        var board = _teamGoalsSlot.LoadedKey == BoardKey(team.Id, language) ? _teamGoalsSlot.Value?.Data : null;
        var teamGoalItems = board?.Goals
            .Where(g => !g.Closed && g.Item?.Id is > 0)
            .Select(g => g.Item!.Id)
            .ToHashSet() ?? [];
        var shown = goals.Items.Where(e => !teamGoalItems.Contains(e.Item?.Id ?? 0)).ToList();
        if (shown.Count == 0)
        {
            return;
        }

        Heading();
        var culture = _localizer.Language == Localizer.German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");
        foreach (var entry in shown)
        {
            var itemId = entry.Item?.Id ?? 0;
            ImGui.PushID($"tg{itemId}");
            using (ar.Card())
            {
                DrawGoalIcon(ar, itemId);
                ImGui.SameLine();
                ImGui.BeginGroup();
                var name = GoalItemName(entry.Item?.Name, itemId);
                ImGui.TextUnformatted(name);
                _goalActions.DrawContextPopup(ar, itemId, "##shareditem");
                DrawSetFromShared(ar, team, entry, name, language);
                if (entry.Way is { Cost.Count: > 0 } way)
                {
                    var costs = string.Join(", ", way.Cost.Select(c => $"{c.Count.ToString("N0", culture)} {GoalItemName(c.Name, c.Id)}"));
                    ar.Paragraph(_localizer.Get(LocKeys.TeamGoalCost, costs), ar.Style.TextMuted);
                }

                ImGui.EndGroup();

                if (entry.Wanted.Count > 0)
                {
                    ar.Gap();
                    DrawGoalWants(ar, entry, culture);
                }
            }

            ImGui.PopID();
            ar.Gap();
        }

        void Heading()
        {
            if (withHeading)
            {
                ar.Heading(T(LocKeys.SharedGoalsSection));
            }
        }
    }

    /// <summary>The members who want a shared item, as a table: who, their state, what they hold.</summary>
    private void DrawGoalWants(ArFrame ar, SharedGoalItem entry, CultureInfo culture)
    {
        TableColumn[] columns =
        [
            new(T(LocKeys.TeamsLineupColName), 1.4f) { Sortable = false },
            new(T(LocKeys.TeamsLineupColStatus)) { Sortable = false, Fit = true },
            new(T(LocKeys.TeamGoalColProgress), 1.6f) { Sortable = false },
        ];
        var sort = -1;
        var ascending = true;
        using var table = ar.Table("##wants", columns, ref sort, ref ascending);
        foreach (var want in entry.Wanted)
        {
            table.Row();
            table.Cell(Who(want.Character, want.Member));
            DrawGoalWant(ar, table, entry, want, culture);
        }
    }

    /// <summary>The state and the progress cells of one member who wants a shared item.</summary>
    private void DrawGoalWant(ArFrame ar, TableScope table, SharedGoalItem entry, SharedGoalWant want, CultureInfo culture)
    {
        if (want.Done is { } done)
        {
            table.CellBadge(done.By switch
            {
                "hand" => T(LocKeys.GoalDoneHand),
                "learned" => T(LocKeys.GoalDoneLearned),
                "held" => T(LocKeys.GoalDoneHeld),
                _ => string.Empty,
            }, BadgeState.Ok);
            table.Cell(string.Empty);
            return;
        }

        if (want.Unused)
        {
            table.CellBadge(T(LocKeys.GoalUnused), BadgeState.Ok);
            table.Cell(string.Empty);
            return;
        }

        table.CellBadge(T(LocKeys.TeamGoalStateOpen), BadgeState.Wait);

        // What the member holds of each cost, against what one costs: the server's numbers side by side. A cost
        // the member hides is left out by the server; the lock says so instead of a 0.
        var parts = new List<string>();
        var hidden = false;
        foreach (var cost in entry.Way?.Cost ?? [])
        {
            if (want.CostHave.FirstOrDefault(c => c.Id == cost.Id) is { } held)
            {
                parts.Add($"{CountsText.Of(held.Have, cost.Count, _localizer)} {GoalItemName(cost.Name, cost.Id)}");
            }
            else if (want.CountsHidden)
            {
                hidden = true;
            }
            else
            {
                parts.Add($"{CountsText.Of(0, cost.Count, _localizer)} {GoalItemName(cost.Name, cost.Id)}");
            }
        }

        if (want.Qty > 1)
        {
            if (want.Held is { } count)
            {
                parts.Insert(0, _localizer.Get(LocKeys.GoalHeldOf, count.ToString("N0", culture), want.Qty.ToString("N0", culture)));
            }
            else
            {
                hidden = true;
            }
        }

        CountsCell(ar, table, parts, hidden);
    }

    /// <summary>
    /// "Als Teamziel festlegen" beside an item members share: for a reader who may manage the team's goals, when the
    /// item is no open goal of the team yet. Something collected in numbers asks how many first, starting from a
    /// closed goal's old quantity.
    /// </summary>
    private void DrawSetFromShared(ArFrame ar, TeamSummary team, SharedGoalItem entry, string name, string language)
    {
        if (!_hasFeature(FeatureNames.TeamGoals) || _teamGoalsSlot.LoadedKey != BoardKey(team.Id, language) || _teamGoalsSlot.Value?.Data is not { } board)
        {
            return;
        }

        var itemId = entry.Item?.Id ?? 0;
        if (!TeamGoalRules.MaySetFromShared(entry, board, itemId > 0 && _isCurrency((uint)itemId)))
        {
            return;
        }

        if (!ar.Button(T(LocKeys.GoalMenuTeam), FontAwesomeIcon.Bullseye, ButtonKind.Tonal, enabled: !_boardWriting))
        {
            return;
        }

        var teamId = team.Id;
        var teamName = team.Name ?? string.Empty;
        if (_countedInNumbers((uint)itemId))
        {
            _quantity.AskForTeam(name, teamName, TeamGoalRules.StartQty(entry, board), quantity => AddTeamGoal(teamId, teamName, itemId, (int)quantity, name, language));
        }
        else
        {
            AddTeamGoal(teamId, teamName, itemId, 1, name, language);
        }
    }

    /// <summary>
    /// Sets a shared item as a goal of the team (off the UI thread). The reply is the team's goals and replaces what
    /// is shown; a failure says why in the words of the context menu.
    /// </summary>
    private void AddTeamGoal(long teamId, string teamName, long itemId, int quantity, string itemName, string language)
    {
        _boardWriting = true;
        _boardMessage = null;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _goals.AddTeamGoalAsync(teamId, itemId, quantity, language, _boardCts.Token).ConfigureAwait(false);
                // The good news as a toast (2.0 review, round 4); a refusal stays on the board.
                if (result.IsSuccess)
                {
                    Notify(_localizer.Get(LocKeys.TeamGoalSet, itemName, teamName), true);
                }
                else
                {
                    _boardMessageGood = false;
                    _boardMessage = TeamGoalMessages.Describe(_localizer, result.Error, itemName);
                }
                if (result.IsSuccess && result.Value?.Data is { } board)
                {
                    KeepBoard(teamId, language, board);
                }
            }
            catch (OperationCanceledException)
            {
                // closing down
            }
            catch (Exception ex)
            {
                _log.Error($"Team goal from a shared one failed: {ex.GetType().Name}.");
            }
            finally
            {
                _boardWriting = false;
            }
        });
    }

    // --- Goal helpers ------------------------------------------------------------------------------

    /// <summary>An item's name as a link to its page on the website, with the goal entries on a right-click.</summary>
    private void DrawGoalItemLink(ArFrame ar, string name, long itemId)
    {
        if (ar.Link($"{name}##teamgoalitem{itemId.ToString(CultureInfo.InvariantCulture)}", LinkKind.External) && itemId > 0)
        {
            OpenApp($"/item/{itemId.ToString(CultureInfo.InvariantCulture)}");
        }

        _goalActions.DrawContextPopup(ar, itemId, "##teamgoalitem");
    }

    private void DrawGoalIcon(ArFrame ar, long itemId)
    {
        var icon = itemId > 0 ? _data.GetExcelSheet<Lumina.Excel.Sheets.Item>()?.GetRowOrDefault((uint)itemId)?.Icon ?? 0 : 0;
        if (icon == 0)
        {
            ImGui.Dummy(new System.Numerics.Vector2(ar.Px(GoalIconSize)));
            return;
        }

        ar.GameIcon((uint)icon, GoalIconSize);
    }

    /// <summary>The server's name, or the game's where the server sends none (<c>#&lt;id&gt;</c>).</summary>
    private string GoalItemName(string? name, long itemId)
    {
        if (!string.IsNullOrEmpty(name) && !name.StartsWith('#'))
        {
            return name;
        }

        return itemId > 0 ? _data.GetExcelSheet<Lumina.Excel.Sheets.Item>()?.GetRowOrDefault((uint)itemId)?.Name.ExtractText() ?? string.Empty : string.Empty;
    }
}
