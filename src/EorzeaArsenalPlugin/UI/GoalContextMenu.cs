using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Plugin.Services;
using EorzeaArsenal.Abstractions;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// "Als Ziel hinzufügen", "Ziel entfernen" and "Als Teamziel festlegen" in the game's context menu of an item
/// (server 1.5, <c>goals-from-plugin</c>, <c>team-goals</c>). What is offered and what a click does is
/// <see cref="GoalItemActions"/>, shared with the plugin's own windows; this class only finds the item the
/// menu is about and hands the entries to the game's menu. Never throws into the game (P3).
/// </summary>
public sealed class GoalContextMenu : IDisposable
{
    private const int HighQualityOffset = 1_000_000;
    private const int CollectableOffset = 500_000;

    /// <summary>How long the last hovered item stands in for the cursor after its tooltip closed.</summary>
    private const long HoverFreshMs = 1_000;

    private readonly IContextMenu _menu;
    private readonly IGameGui _gameGui;
    private readonly GoalItemActions _actions;
    private readonly ILog _log;
    private readonly HashSet<string> _unresolvedAddons = new(StringComparer.Ordinal);
    private readonly HashSet<string> _emptyAddons = new(StringComparer.Ordinal);
    private ulong _lastHovered;
    private long _lastHoveredAt = long.MinValue / 2;

    /// <summary>Listens for the game's context menus.</summary>
    /// <param name="menu">Dalamud's context menu service.</param>
    /// <param name="gameGui">For the item under the cursor in menus that are not an inventory's.</param>
    /// <param name="actions">What may be done with an item for goals, shared with the plugin's windows.</param>
    /// <param name="log">Diagnostics sink.</param>
    public GoalContextMenu(IContextMenu menu, IGameGui gameGui, GoalItemActions actions, ILog log)
    {
        _menu = menu;
        _gameGui = gameGui;
        _actions = actions;
        _log = log;
        _menu.OnMenuOpened += OnMenuOpened;
        _gameGui.HoveredItemChanged += OnHoveredItemChanged;
    }

    private void OnMenuOpened(IMenuOpenedArgs args)
    {
        try
        {
            var itemId = ItemOf(args);
            if (itemId == 0)
            {
                return;
            }

            var entries = _actions.EntriesFor(itemId, ownStorage: args.Target is MenuTargetInventory);
            if (entries.Count == 0 && args.AddonName is { } addon && _emptyAddons.Add(addon))
            {
                _log.Info($"Goal menu in {addon}: item {itemId}, nothing to offer.");
            }

            foreach (var entry in entries)
            {
                if (entry.Children is { } children)
                {
                    var items = children.Select(c => (IMenuItem)Named(c.Label, c.Run)).ToList();
                    args.AddMenuItem(new MenuItem
                    {
                        Name = entry.Label,
                        PrefixChar = 'E',
                        PrefixColor = 37,
                        IsSubmenu = true,
                        OnClicked = clicked => clicked.OpenSubmenu(items),
                    });
                }
                else
                {
                    args.AddMenuItem(Named(entry.Label, entry.Run));
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Goal menu failed: {ex.GetType().Name}.");
        }
    }

    /// <summary>
    /// The item the menu is about: an inventory slot's item, or, in another window's menu that is not about a
    /// character (a shop, an exchange, the Gold Saucer's prizes), the item under the cursor. The HQ and
    /// collectable offsets are taken off.
    /// </summary>
    private uint ItemOf(IMenuOpenedArgs args)
    {
        if (args.Target is MenuTargetInventory inventory && inventory.TargetItem is { } item && item.BaseItemId > 0)
        {
            return item.BaseItemId;
        }

        // A menu about another player is never about an item. Any other menu of a window (a shop, an exchange,
        // the Gold Saucer's prizes) is about the item under the cursor, if there is one; some of them carry a
        // name or an object in the target, so neither rules an item out.
        if (args.AddonName is not { } addon || args.Target is MenuTargetDefault { TargetContentId: not 0 })
        {
            return 0;
        }

        var hovered = Hovered();
        if (hovered == 0 && _unresolvedAddons.Add(addon))
        {
            // Once per window and session: where the menu finds no item, so a window that never offers the entries
            // can be told apart from one where the goals were simply not read yet. No name is written, only whether
            // the target carries one.
            var named = args.Target is MenuTargetDefault { TargetName: { Length: > 0 } } ? "named" : "unnamed";
            var age = Environment.TickCount64 - _lastHoveredAt;
            _log.Info($"Goal menu: no item found in {addon} ({args.Target.GetType().Name}, {named}, hovered {_gameGui.HoveredItem}, last hover {(age < 60_000 ? $"{age} ms" : "long")} ago).");
        }

        return hovered;
    }

    /// <summary>
    /// The item under the cursor. Opening a menu closes the item's tooltip, and with it the game reports no
    /// hovered item any more in some windows (shop lists), so the last item hovered counts while it is fresh:
    /// a right-click follows the hover at once.
    /// </summary>
    private uint Hovered()
    {
        var raw = _gameGui.HoveredItem;
        if (raw == 0 && Environment.TickCount64 - _lastHoveredAt <= HoverFreshMs)
        {
            raw = _lastHovered;
        }

        if (raw > HighQualityOffset)
        {
            raw -= HighQualityOffset;
        }
        else if (raw > CollectableOffset)
        {
            raw -= CollectableOffset;
        }

        return raw is > 0 and < CollectableOffset ? (uint)raw : 0;
    }

    private void OnHoveredItemChanged(object? sender, ulong item)
    {
        if (item != 0)
        {
            _lastHovered = item;
            _lastHoveredAt = Environment.TickCount64;
        }
    }

    private static MenuItem Named(string text, Action? onClick) => new()
    {
        Name = text,
        PrefixChar = 'E',
        PrefixColor = 37,
        OnClicked = _ => onClick?.Invoke(),
    };

    /// <inheritdoc />
    public void Dispose()
    {
        _menu.OnMenuOpened -= OnMenuOpened;
        _gameGui.HoveredItemChanged -= OnHoveredItemChanged;
    }
}
