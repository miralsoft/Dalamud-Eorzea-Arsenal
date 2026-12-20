using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using FFXIVClientStructs.FFXIV.Client.Game;
using LuminaItem = Lumina.Excel.Sheets.Item;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>One thing the player may do with an item for goals: an entry to click, or a submenu of them.</summary>
/// <param name="Label">The entry's text.</param>
/// <param name="Run">What a click does, or <see langword="null"/> for a submenu.</param>
/// <param name="Children">The entries of a submenu (the teams), or <see langword="null"/>.</param>
public sealed record GoalItemEntry(string Label, Action? Run, IReadOnlyList<GoalItemEntry>? Children = null);

/// <summary>
/// What the player may do with an item for goals, and doing it: "Als Ziel hinzufügen", "Zum Sammeln",
/// "Ziel entfernen" and "Als Teamziel festlegen", the same everywhere an item is shown. The game's context
/// menu (<see cref="GoalContextMenu"/>) and the plugin's own windows (a right-click on an item, see
/// <see cref="DrawMenuItems"/>) both draw these entries, so they can never offer different things. The choice
/// comes from the goals last read (<see cref="GoalsService.ChoicesFor"/>, <see cref="GoalsService.TeamChoicesFor"/>);
/// the outcome goes to the player's own chat. Never throws into the game (P3).
/// </summary>
public sealed class GoalItemActions : IDisposable
{
    private readonly IDataManager _data;
    private readonly IUnlockState _unlocks;
    private readonly GoalsService _goals;
    private readonly Localizer _localizer;
    private readonly Func<bool> _offered;
    private readonly Func<bool> _shown;
    private readonly Func<string?> _cidHash;
    private readonly Func<int, string> _itemName;
    private readonly Action<string> _chat;
    private readonly GoalQuantityWindow _quantity;
    private readonly Action _goalsChanged;
    private readonly Func<bool> _learnOrCollect;
    private readonly Func<bool> _teamGoalsOffered;
    private readonly Func<uint, bool> _isCurrency;
    private readonly ILog _log;
    private readonly CancellationTokenSource _cts = new();
    private volatile bool _writing;

    /// <summary>Creates the goal actions.</summary>
    /// <param name="data">The game data, to know a real item.</param>
    /// <param name="unlocks">Whether the item's unlock is learned.</param>
    /// <param name="goals">The goals service.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="offered">Whether the entries may show now (the server's feature, a key, the terms).</param>
    /// <param name="shown">Whether the goals are read at all (<c>goals-progress</c>), for the mark of a piece.</param>
    /// <param name="cidHash">The logged-in character, or <see langword="null"/>.</param>
    /// <param name="itemName">The game's name of an item, for the chat line.</param>
    /// <param name="chat">Prints a line in the player's own chat.</param>
    /// <param name="quantity">Asks how many, for something collected in numbers.</param>
    /// <param name="goalsChanged">Called after a goal was added or removed (the tracked list follows the goals).</param>
    /// <param name="learnOrCollect">Whether the server takes a goal's purpose (<c>unlock-kinds</c>).</param>
    /// <param name="teamGoalsOffered">Whether the server takes goals of a team (<c>team-goals</c>).</param>
    /// <param name="isCurrency">Whether an item is gil or a currency, which is no goal of a team.</param>
    /// <param name="log">Diagnostics sink.</param>
    public GoalItemActions(
        IDataManager data,
        IUnlockState unlocks,
        GoalsService goals,
        Localizer localizer,
        Func<bool> offered,
        Func<bool> shown,
        Func<string?> cidHash,
        Func<int, string> itemName,
        Action<string> chat,
        GoalQuantityWindow quantity,
        Action goalsChanged,
        Func<bool> learnOrCollect,
        Func<bool> teamGoalsOffered,
        Func<uint, bool> isCurrency,
        ILog log)
    {
        _data = data;
        _unlocks = unlocks;
        _goals = goals;
        _localizer = localizer;
        _offered = offered;
        _shown = shown;
        _cidHash = cidHash;
        _itemName = itemName;
        _chat = chat;
        _quantity = quantity;
        _goalsChanged = goalsChanged;
        _learnOrCollect = learnOrCollect;
        _teamGoalsOffered = teamGoalsOffered;
        _isCurrency = isCurrency;
        _log = log;
    }

    /// <summary>
    /// The entries for an item now: none while a write runs, before the goals were read, without a character,
    /// for an id the game does not know, or where nothing applies. Framework thread only (it asks the game
    /// whether the item's unlock is learned).
    /// </summary>
    /// <param name="itemId">The item, without the HQ or collectable offset.</param>
    /// <param name="ownStorage">The item sits in the player's own storage (the inventory's context menu).</param>
    /// <returns>The entries, in the order to show them.</returns>
    public IReadOnlyList<GoalItemEntry> EntriesFor(uint itemId, bool ownStorage)
    {
        if (itemId == 0 || _writing || !_offered() || _cidHash() is not { Length: > 0 } cid
            || !_data.GetExcelSheet<LuminaItem>().TryGetRow(itemId, out var row) || row.Name.IsEmpty)
        {
            return [];
        }

        var entries = new List<GoalItemEntry>();
        var unlockable = _unlocks.IsItemUnlockable(row);
        var facts = new GoalItemFacts(
            Unlockable: unlockable,
            Learned: unlockable && _unlocks.IsItemUnlocked(row),
            Sellable: !row.IsUntradable && row.ItemSearchCategory.RowId > 0,
            Stacks: row.StackSize > 1,
            OwnStorage: ownStorage);
        foreach (var choice in _goals.ChoicesFor(itemId, facts, _learnOrCollect()))
        {
            switch (choice.Action)
            {
                case GoalMenuAction.Add:
                    entries.Add(new GoalItemEntry(T(LocKeys.GoalMenuAdd), () => Add(itemId, null, collect: false, cid)));
                    break;
                case GoalMenuAction.AddWithQuantity:
                    entries.Add(new GoalItemEntry(T(LocKeys.GoalMenuAdd), () =>
                        _quantity.Ask(_itemName((int)itemId), BagCount(itemId), quantity => Add(itemId, quantity, collect: false, cid))));
                    break;
                case GoalMenuAction.AddToCollect:
                    entries.Add(new GoalItemEntry(T(LocKeys.GoalMenuCollect), () =>
                        _quantity.Ask(_itemName((int)itemId), BagCount(itemId), quantity => Add(itemId, quantity, collect: true, cid))));
                    break;
                case GoalMenuAction.Remove when choice.Goal is { } goal:
                    entries.Add(new GoalItemEntry(T(LocKeys.GoalMenuRemove), () => Remove(goal.Id, itemId, cid)));
                    break;
            }
        }

        // "Als Teamziel festlegen": only the teams where the player holds the right, one per call. One team is
        // one entry naming it; several are a submenu to choose from. Something collected in numbers (it stacks,
        // unlocks nothing and is not unique) asks how many each character is to have; the rest is one.
        if (_teamGoalsOffered())
        {
            var teams = _goals.TeamChoicesFor(itemId, _isCurrency(itemId));
            var askQuantity = TeamGoalRules.CountedInNumbers(unlockable, row.StackSize, row.IsUnique);
            void SetFor(TeamRef team)
            {
                if (askQuantity)
                {
                    _quantity.AskForTeam(_itemName((int)itemId), team.Name ?? string.Empty, quantity => AddForTeam(team, itemId, (int)quantity));
                }
                else
                {
                    AddForTeam(team, itemId, 1);
                }
            }

            if (teams.Count == 1)
            {
                var only = teams[0];
                entries.Add(new GoalItemEntry(_localizer.Get(LocKeys.GoalMenuTeamOne, only.Name ?? string.Empty), () => SetFor(only)));
            }
            else if (teams.Count > 1)
            {
                var children = teams.Select(t => new GoalItemEntry(t.Name ?? string.Empty, () => SetFor(t))).ToList();
                entries.Add(new GoalItemEntry(T(LocKeys.GoalMenuTeam), null, children));
            }
        }

        return entries;
    }

    /// <summary>
    /// Draws the entries for an item inside a right-click popup that is already open, after a separator when
    /// the popup holds other entries above. Draws nothing where nothing applies.
    /// </summary>
    /// <param name="ar">The frame of the menu.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="separatorFirst">Whether to draw a separator before the entries.</param>
    public void DrawMenuItems(ArFrame ar, long itemId, bool separatorFirst = true)
    {
        try
        {
            var entries = itemId is > 0 and <= uint.MaxValue ? EntriesFor((uint)itemId, ownStorage: false) : [];
            if (entries.Count == 0)
            {
                return;
            }

            if (separatorFirst)
            {
                ar.MenuSeparator();
            }

            // The library's rows and submenu, so the teams open in the themed frame like the rest of the menu.
            foreach (var entry in entries)
            {
                if (entry.Children is { } children)
                {
                    if (ar.BeginSubmenu(entry.Label))
                    {
                        foreach (var child in children)
                        {
                            if (ar.MenuItem(child.Label))
                            {
                                child.Run?.Invoke();
                            }
                        }

                        ar.EndMenu();
                    }
                }
                else if (ar.MenuItem(entry.Label))
                {
                    entry.Run?.Invoke();
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Goal entries failed: {ex.GetType().Name}.");
        }
    }

    /// <summary>
    /// A right-click popup of its own for an item that has none yet (a name drawn as text): only the goal
    /// entries. Call right after drawing the item. The entries are worked out on the click, not every frame,
    /// and nothing opens where none applies.
    /// </summary>
    /// <param name="ar">The frame of the page.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="popupId">The popup's id, unique among the items drawn in the window this frame.</param>
    public void DrawContextPopup(ArFrame ar, long itemId, string popupId)
    {
        if (ImGui.IsItemClicked(ImGuiMouseButton.Right) && HasEntries(itemId))
        {
            ImGui.OpenPopup(popupId);
        }

        if (!ar.BeginMenu(popupId))
        {
            return;
        }

        DrawMenuItems(ar, itemId, separatorFirst: false);
        ar.EndMenu();
    }

    /// <summary>Whether a right-click on the item would offer anything. Framework thread only.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns><see langword="true"/> when at least one entry applies.</returns>
    public bool HasEntries(long itemId)
    {
        try
        {
            return itemId is > 0 and <= uint.MaxValue && EntriesFor((uint)itemId, ownStorage: false).Count > 0;
        }
        catch (Exception ex)
        {
            _log.Error($"Goal entries failed: {ex.GetType().Name}.");
            return false;
        }
    }

    /// <summary>
    /// The mark under a piece shown elsewhere than its own tooltip (a BiS target, an advisor step): "Als Ziel
    /// gesetzt · auch Teamziel von …", "Teamziel von …", "Ziel erledigt", or <see langword="null"/>. From the goals
    /// last read (<see cref="GoalHints.Mark"/>), no call of its own.
    /// </summary>
    /// <param name="itemId">The piece.</param>
    /// <returns>The mark, or <see langword="null"/>.</returns>
    public string? MarkFor(long itemId) => _shown() ? GoalHints.Mark(_goals.Mine, itemId, _localizer) : null;

    private string T(string key) => _localizer.Get(key);

    private void AddForTeam(TeamRef team, uint itemId, int quantity)
    {
        var name = _itemName((int)itemId);
        var teamName = team.Name ?? string.Empty;
        var language = Language();
        _writing = true;
        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _goals.AddTeamGoalAsync(team.Id, itemId, quantity, language, _cts.Token).ConfigureAwait(false);
                _chat(result.IsSuccess
                    ? _localizer.Get(LocKeys.TeamGoalSet, name, teamName)
                    : TeamGoalMessages.Describe(_localizer, result.Error, name));
                if (result.IsSuccess)
                {
                    // The team's goals join the tracked list (their items and costs, the goals to learn).
                    _goalsChanged();
                }
            }
            catch (OperationCanceledException)
            {
                // shutting down
            }
            catch (Exception ex)
            {
                _log.Error($"Team goal set failed: {ex.GetType().Name}.");
            }
            finally
            {
                _writing = false;
            }
        });
    }

    /// <summary>What the bags hold of the item, NQ and HQ, as a hint for the quantity. Framework thread only.</summary>
    private unsafe int BagCount(uint itemId)
    {
        try
        {
            var inventory = InventoryManager.Instance();
            return inventory == null ? 0 : inventory->GetInventoryItemCount(itemId) + inventory->GetInventoryItemCount(itemId, true);
        }
        catch (Exception ex)
        {
            _log.Error($"Goal bag count failed: {ex.GetType().Name}.");
            return 0;
        }
    }

    private void Add(uint itemId, long? quantity, bool collect, string cid)
    {
        var name = _itemName((int)itemId);
        Write(
            () => _goals.AddAsync(itemId, quantity, collect, Language(), cid, _cts.Token),
            _localizer.Get(LocKeys.GoalAdded, name),
            name);
    }

    private void Remove(long goalId, uint itemId, string cid)
    {
        var name = _itemName((int)itemId);
        Write(
            () => _goals.RemoveAsync(goalId, Language(), cid, _cts.Token),
            _localizer.Get(LocKeys.GoalRemoved, name),
            name);
    }

    private void Write(Func<Task<ApiError?>> call, string success, string name)
    {
        _writing = true;
        _ = Task.Run(async () =>
        {
            try
            {
                var error = await call().ConfigureAwait(false);
                _chat(error is null ? success : GoalMessages.Describe(_localizer, error, name));
                if (error is null)
                {
                    _goalsChanged();
                }
            }
            catch (OperationCanceledException)
            {
                // shutting down
            }
            catch (Exception ex)
            {
                _log.Error($"Goal change failed: {ex.GetType().Name}.");
            }
            finally
            {
                _writing = false;
            }
        });
    }

    private string Language() => _localizer.Language == Localizer.German ? Localizer.German : Localizer.English;

    /// <inheritdoc />
    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
