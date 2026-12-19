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
    private int _tab;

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

        ar.Paragraph(T(LocKeys.GoalsHint));
        DrawRefresh(ar);
        ImGui.SameLine();
        if (ar.Button(T(LocKeys.GoalsOpenWeb), ButtonKind.Text))
        {
            _openLink(_webAppBase() + GoalLinks.Path(null, German));
        }

        if (_message is { } message)
        {
            ar.Callout(T(LocKeys.GoalOpen), message, CalloutKind.Info);
        }

        if (_teamGoals.Message is { } answerMessage)
        {
            ar.Callout(T(LocKeys.GoalOpen), answerMessage, CalloutKind.Info);
        }

        if (_goals.LastError is { } error && !_goals.Loading)
        {
            ar.Callout(T(LocKeys.GoalOpen), error.Kind == ApiErrorKind.NotFound ? T(LocKeys.GoalsNotSynced) : T(LocKeys.GoalsError, Code(error)), CalloutKind.Error);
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
        var tabs = new List<(string Label, Action<ArFrame> Draw)>
        {
            (T(LocKeys.GoalsOpenSection), a => DrawOpen(a, mine, cid)),
        };
        if (mine.TeamGoals.Count > 0)
        {
            tabs.Add((T(LocKeys.GoalsFromTeamsSection), a => DrawFromTeams(a, mine)));
        }

        if (mine.Plan.Count > 0)
        {
            tabs.Add((T(LocKeys.GoalsPlanSection), a => DrawPlan(a, mine)));
        }

        tabs.Add((T(LocKeys.GoalsDoneSection), a => DrawDone(a, mine, cid)));

        ar.Gap();
        _tab = Math.Clamp(_tab, 0, tabs.Count - 1);
        ar.Tabs("##goalTabs", ref _tab, [.. tabs.Select(t => t.Label)]);
        ar.Gap();
        tabs[_tab].Draw(ar);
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
                DrawItemLink(ar, goal.Item?.Name, goal.Item?.Id ?? 0);
                DrawRemove(ar, goal, cid);
                DrawShare(ar, goal, mine, cid);

                // A goal to collect an item to learn counts what is held, not whether it is learned; "to collect"
                // only says something for an item to learn, anything else is always collected.
                var collect = string.Equals(goal.Purpose, GoalPurposes.Collect, StringComparison.Ordinal);
                if (collect && goal.Learnable)
                {
                    ar.Caption(T(LocKeys.GoalPurposeCollect));
                }

                DrawTeamsOf(ar, goal, mine);

                // An exchange item: what it is exchanged for, as the server names it.
                if (GoalBuysText.Line(goal.Buys, _localizer) is { } buys)
                {
                    ar.Caption(buys);
                }

                if (goal.Unused)
                {
                    ar.Badge(T(LocKeys.GoalUnused), BadgeState.Ok, compact: true);
                }
                else if ((!goal.Learnable || collect) && goal.Qty > 1)
                {
                    ar.Paragraph(T(LocKeys.GoalHeldOf, Number(goal.Held), Number(goal.Qty)), ar.Style.Text);
                }
                else if (goal.Held > 0)
                {
                    ar.Paragraph(T(LocKeys.GoalHeld, Number(goal.Held)), ar.Style.Text);
                }

                foreach (var cost in goal.Progress?.Cost ?? [])
                {
                    DrawCost(ar, cost);
                }

                // Nothing to pay: where the item comes from, as the server says it (goals-source).
                _teamGoals.DrawSource(ar, GoalSourceRules.ForOwn(goal));
                ImGui.PopItemWidth();
                ImGui.EndGroup();
            }

            ImGui.PopID();
            ar.Gap();
        }
    }

    /// <summary>The teams an own goal is shown to and the teams that have it as their goal too.</summary>
    private void DrawTeamsOf(ArFrame ar, Goal goal, MyGoals mine)
    {
        if (goal.Teams.Count > 0)
        {
            var names = goal.Teams
                .Select(id => mine.MyTeams.FirstOrDefault(t => t.Id == id)?.Name)
                .Where(name => !string.IsNullOrEmpty(name))
                .ToList();
            if (names.Count > 0)
            {
                ar.Caption(T(LocKeys.GoalInTeams, string.Join(", ", names)));
            }
        }

        if (goal.AlsoTeam.Count > 0)
        {
            ar.Caption(T(LocKeys.GoalAlsoTeam, string.Join(", ", goal.AlsoTeam)));
        }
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
        _goalActions.DrawContextPopup(cost.Id, string.Create(CultureInfo.InvariantCulture, $"##goalcost{cost.Id}"));
        if (cost.Missing > 0)
        {
            ImGui.SameLine();
            ar.Badge(T(LocKeys.GoalMissing, Number(cost.Missing)), BadgeState.Wait, compact: true);
        }
    }

    /// <summary>The plan: every item still needed over all open goals, with the goals it is for.</summary>
    private void DrawPlan(ArFrame ar, MyGoals mine)
    {
        foreach (var row in mine.Plan)
        {
            ImGui.PushID($"plan{row.Id}");
            ar.Ingredient(Icon(row.Id), Name(row.Name, row.Id), Clamp(row.Have), Clamp(row.Need));
            _goalActions.DrawContextPopup(row.Id, "##planitem");
            if (row.Missing > 0)
            {
                ImGui.SameLine();
                ar.Badge(T(LocKeys.GoalMissing, Number(row.Missing)), BadgeState.Wait, compact: true);
            }

            if (row.Goals.Count > 0)
            {
                ar.Caption(T(LocKeys.GoalForGoals, string.Join(", ", row.Goals)));
            }

            ar.Divider();
            ImGui.PopID();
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

        DrawClearDone(ar, done.Count, cid);
        foreach (var goal in done)
        {
            ImGui.PushID($"done{goal.Id}");
            DrawIcon(ar, goal.Item?.Id ?? 0, 28f);
            ImGui.SameLine();
            ImGui.BeginGroup();
            DrawItemLink(ar, goal.Item?.Name, goal.Item?.Id ?? 0);
            DrawRemove(ar, goal, cid);
            var why = goal.Done?.By switch
            {
                "hand" => T(LocKeys.GoalDoneHand),
                "learned" => T(LocKeys.GoalDoneLearned),
                "held" => T(LocKeys.GoalDoneHeld),
                _ => string.Empty,
            };
            var at = goal.Done?.At is { Length: >= 10 } stamp ? $"  ·  {Day(stamp)}" : string.Empty;
            ar.Badge(why + at, BadgeState.Ok, compact: true);
            ImGui.EndGroup();
            ar.Divider();
            ImGui.PopID();
        }
    }

    /// <summary>
    /// "Erledigte entfernen" (<c>goals-clear-done</c>): a question names how many go and that it cannot be undone;
    /// only "remove" sends. Open goals stay, and "done" is the server's.
    /// </summary>
    private void DrawClearDone(ArFrame ar, int doneCount, string cid)
    {
        if (!_clearOffered())
        {
            return;
        }

        if (ar.Button(T(LocKeys.GoalsClearDone), ButtonKind.Danger, enabled: !_writing))
        {
            ar.OpenConfirm("##clearDone");
        }

        var ask = doneCount == 1 ? T(LocKeys.GoalsClearDoneAskOne) : T(LocKeys.GoalsClearDoneAskMany, doneCount.ToString("N0", Culture));
        if (ar.ConfirmDialog("##clearDone", T(LocKeys.GoalsClearDone), ask, T(LocKeys.GoalsClearDoneYes), destructive: true) == ConfirmResult.Confirmed)
        {
            ClearDone(cid);
        }

        ar.Gap();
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

    /// <summary>An item's name as a link to its page on the website, at what the character holds of it.</summary>
    private void DrawItemLink(ArFrame ar, string? name, long itemId)
    {
        ar.Paragraph(Name(name, itemId), ar.Style.AccentText);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }

        if (ImGui.IsItemClicked() && itemId > 0)
        {
            _openLink($"{_webAppBase()}/item/{itemId.ToString(CultureInfo.InvariantCulture)}#besitz");
        }

        // A right-click offers the goal entries, as the game's context menu does.
        _goalActions.DrawContextPopup(itemId, string.Create(CultureInfo.InvariantCulture, $"##goalitem{itemId}"));
    }

    /// <summary>"Ziel entfernen", which asks with a second click; only where the server takes it from a key.</summary>
    private void DrawRemove(ArFrame ar, Goal goal, string cid)
    {
        if (!_writeOffered() || _writing)
        {
            return;
        }

        if (ar.ArmButton(T(LocKeys.GoalMenuRemove), 4f, ButtonKind.Text))
        {
            Remove(goal, cid);
        }
    }

    /// <summary>
    /// "Teilen" (<c>goals-share-from-plugin</c>): the player's teams, ticked where the goal is shown; a tick or
    /// untick sends the whole list at once. Nobody is told; the team sees it under what members share.
    /// </summary>
    private void DrawShare(ArFrame ar, Goal goal, MyGoals mine, string cid)
    {
        if (!_shareOffered() || mine.MyTeams.Count == 0)
        {
            return;
        }

        ImGui.SameLine();
        ar.Button(T(LocKeys.GoalShare), ButtonKind.Text, enabled: !_writing);
        if (!ar.BeginPopover("##goalShare"))
        {
            return;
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
