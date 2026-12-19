using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Plugin.Services;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;
using EorzeaArsenal.Plugin.Gear;
using EorzeaArsenal.Plugin.Services;
using EorzeaArsenal.Plugin.UI.Pages;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>The tone of a line of the BiS and goals blocks, which picks its colour in the overlay and in the game's tooltip.</summary>
public enum TooltipTone
{
    /// <summary>The text's own colour.</summary>
    Plain,

    /// <summary>Reached, enough, held.</summary>
    Good,

    /// <summary>The right item with something still off, or a count still short.</summary>
    Partly,

    /// <summary>The wrong item, an empty slot, something not held.</summary>
    Bad,

    /// <summary>A hint about the plugin rather than the item.</summary>
    Hint,

    /// <summary>A heading, or a goal named under a piece.</summary>
    Accent,
}

/// <summary>
/// A safe, additive hover overlay. When the user hovers an equippable item, it looks up the BiS
/// target for that item's <b>slot</b> in the currently selected gearset and shows: the target
/// item name, the target materia (what to socket), whether you own the target, and how your
/// equipped piece compares. It is a window in the ArsenalUI theme docked to the native item tooltip
/// (above it, or below when there is no room; on the cursor side), and never touches the native
/// tooltip, so it cannot crash the client and is patch-stable (P2/P6). Registered on the UI draw loop.
/// </summary>
public sealed class BisTooltip
{
    private const float FrameInset = 26f;
    private const float Gap = 1f;
    private const float ScreenPadding = 4f;
    private const float SubIndent = 16f;

    private const ImGuiWindowFlags Flags =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav |
        ImGuiWindowFlags.AlwaysAutoResize;

    private static readonly CharacterDto LiveCharacter = new()
    {
        Name = string.Empty,
        World = string.Empty,
        CidHash = new string('0', 64),
    };

    private readonly ArsenalUi? _ui;
    private readonly PluginConfig _config;
    private readonly Localizer _localizer;
    private readonly IGameGui _gameGui;
    private readonly BisService _bis;
    private readonly GameGearSource _gearSource;
    private readonly ObtainService _obtain;
    private readonly SourcingView _sourcing;
    private readonly ILog _log;
    private readonly Func<long, IReadOnlyList<GoalHintLine>> _goalHints;
    private readonly Func<long, string?> _goalMark;

    private Vector2 _lastSize = new(260f, 90f);
    private int _cachedItemId = -1;
    private int _cachedGearIndex = -2;
    private ulong _cachedEquippedSig;
    private List<OverlayLine> _cachedLines = [];
    private string? _cachedHint;
    private IReadOnlyList<GoalHintLine> _goalLines = [];
    private bool _showBisNow;

    /// <summary>Creates the overlay.</summary>
    /// <param name="ui">The ArsenalUI host the overlay draws its content with.</param>
    /// <param name="config">Live config (holds the on/off toggle).</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="gameGui">Provides the hovered item id and addon bounds.</param>
    /// <param name="bis">The shared BiS cache/lookup.</param>
    /// <param name="gearSource">Provides the current gearset index, item names and ownership.</param>
    /// <param name="obtain">Chain-complete "how to get it" sourcing for a not-owned target.</param>
    /// <param name="world">Game actions (owned counts, map) for the sourcing renderer.</param>
    /// <param name="holdings">Server-side owned counts (retainers included) for the sourcing renderer.</param>
    /// <param name="log">Diagnostics sink (so a draw failure is recorded, never thrown into the game).</param>
    /// <param name="goalHints">The goal lines for an item (server 1.5), from the goals last read; empty where goals are not offered.</param>
    /// <param name="goalMark">Whether a BiS target is a goal, and of which teams, as a short line under it.</param>
    public BisTooltip(ArsenalUi ui, PluginConfig config, Localizer localizer, IGameGui gameGui, BisService bis, GameGearSource gearSource, ObtainService obtain, IWorldActions world, HoldingsService holdings, ILog log, Func<long, IReadOnlyList<GoalHintLine>> goalHints, Func<long, string?> goalMark)
    {
        _ui = ui;
        _config = config;
        _localizer = localizer;
        _gameGui = gameGui;
        _bis = bis;
        _gearSource = gearSource;
        _obtain = obtain;
        _sourcing = new SourcingView(localizer, world, obtain, holdings, id => gearSource.GetItemIconId((int)id));
        _log = log;
        _goalHints = goalHints;
        _goalMark = goalMark;
    }

    /// <summary>
    /// The 1.x signature, without the host, kept only so the plugin builds until its wiring passes the host
    /// (step 3 of the 2.0 migration). Without a host the overlay draws nothing; the lines for the game's own
    /// tooltip work as before. Remove it with that wiring.
    /// </summary>
    /// <param name="config">Live config (holds the on/off toggle).</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="gameGui">Provides the hovered item id and addon bounds.</param>
    /// <param name="bis">The shared BiS cache/lookup.</param>
    /// <param name="gearSource">Provides the current gearset index, item names and ownership.</param>
    /// <param name="obtain">Chain-complete "how to get it" sourcing for a not-owned target.</param>
    /// <param name="world">Game actions (owned counts, map) for the sourcing renderer.</param>
    /// <param name="holdings">Server-side owned counts (retainers included) for the sourcing renderer.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="goalHints">The goal lines for an item (server 1.5).</param>
    /// <param name="goalMark">Whether a BiS target is a goal, and of which teams.</param>
    public BisTooltip(PluginConfig config, Localizer localizer, IGameGui gameGui, BisService bis, GameGearSource gearSource, ObtainService obtain, IWorldActions world, HoldingsService holdings, ILog log, Func<long, IReadOnlyList<GoalHintLine>> goalHints, Func<long, string?> goalMark)
        : this(null!, config, localizer, gameGui, bis, gearSource, obtain, world, holdings, log, goalHints, goalMark)
    {
    }

    /// <summary>The heading of the goals block, the same in the window and in the game's tooltip.</summary>
    public string GoalsHeader => T(LocKeys.GoalTooltipHeader);

    /// <summary>The heading of the BiS block, the same in the window and in the game's tooltip.</summary>
    public string Header => T(LocKeys.BisTooltipHeader);

    /// <summary>The tone of the headings, for <see cref="GameTooltipColor"/>.</summary>
    public static TooltipTone HeaderTone => TooltipTone.Accent;

    private string T(string key) => _localizer.Get(key);

    /// <summary>Draws the overlay; wrapped so a failure is never thrown into the game UI loop (P2).</summary>
    public void Draw()
    {
        try
        {
            DrawInternal();
        }
        catch (Exception ex)
        {
            _log.Error($"BiS overlay draw failed: {ex.GetType().Name}.");
        }
    }

    /// <summary>The tone of a goal line, the same scale as the BiS lines (so the game's tooltip maps it too).</summary>
    /// <param name="tone">The line's tone.</param>
    /// <returns>The tone.</returns>
    public static TooltipTone ToneOf(GoalHintTone tone) => tone switch
    {
        GoalHintTone.Good => TooltipTone.Good,
        GoalHintTone.Missing => TooltipTone.Partly,
        _ => TooltipTone.Plain,
    };

    /// <summary>The goal lines for the hovered item, for the game's tooltip. Framework thread.</summary>
    /// <returns>The lines, empty when the item is neither a goal nor a cost of one.</returns>
    public IReadOnlyList<GoalHintLine> GoalLinesForHovered()
    {
        var raw = _gameGui.HoveredItem;
        return raw is 0 or > uint.MaxValue ? [] : _goalHints(ItemIdNormalizer.Normalize((uint)raw));
    }

    /// <summary>
    /// The short form for the game's own tooltip: what the window says for the hovered item, as toned lines
    /// of text without icons and without the sourcing chain, which needs the window's room.
    /// </summary>
    /// <returns>The lines, empty when there is nothing to say for this item. Framework thread.</returns>
    public IReadOnlyList<(string Text, TooltipTone Tone)> TooltipLines()
    {
        var raw = _gameGui.HoveredItem;
        if (raw is 0 or > uint.MaxValue)
        {
            return [];
        }

        var itemId = ItemIdNormalizer.Normalize((uint)raw);
        var gearIndex = _gearSource.GetCurrentGearsetIndex();
        var lines = BuildLines(itemId, gearIndex);
        var text = new List<(string, TooltipTone)>();
        if (lines.Count == 0)
        {
            if (NoTargetHint(itemId, gearIndex) is { } hint)
            {
                text.Add((hint, TooltipTone.Hint));
            }

            return text;
        }

        foreach (var line in lines)
        {
            AddTextLines(text, line);
        }

        return text;
    }

    /// <summary>
    /// The game's own colour (a row of its <c>UIColor</c> sheet) a line takes in the game's tooltip, or
    /// <see langword="null"/> for the tooltip's own text colour.
    /// </summary>
    /// <remarks>
    /// A row of the sheet has a value per UI theme, so the game picks the shade that reads on its light or dark
    /// tooltip, the way the lines of other plugins there are coloured. A fixed RGB colour came out with a dark
    /// edge around every letter and read badly on the light tooltip. The rows, light-theme shade in brackets:
    /// 45 green (#199400), 508 red (#C34646), 32 orange (#A34C00), 25 yellow (#919111), 37 blue (#005791).
    /// </remarks>
    /// <param name="tone">The line's tone.</param>
    /// <returns>The <c>UIColor</c> row for the game's tooltip.</returns>
    public static uint? GameTooltipColor(TooltipTone tone) => tone switch
    {
        TooltipTone.Good => 45u,
        TooltipTone.Bad => 508u,
        TooltipTone.Partly => 32u,
        TooltipTone.Hint => 25u,
        TooltipTone.Accent => 37u,
        _ => null,
    };

    private void DrawInternal()
    {
        // No host yet (the 1.x signature): nothing to draw the theme with.
        if (_ui is not { } ui || !_config.Enabled || _config.BisPlacement == BisTooltipPlacement.Tooltip)
        {
            return;
        }

        var raw = _gameGui.HoveredItem;
        if (raw is 0 or > uint.MaxValue)
        {
            return;
        }

        var itemId = ItemIdNormalizer.Normalize((uint)raw);

        // The goals block (server 1.5) shows with or without the BiS block: it has its own reason to be there.
        _goalLines = _goalHints(itemId);
        var showBis = _config.ShowBisTooltip;
        if (showBis)
        {
            var gearIndex = _gearSource.GetCurrentGearsetIndex();
            var equippedSig = _gearSource.GetEquippedSignature();

            // Recompute when the hovered item, the gearset, or the worn gear changes, so the comparison
            // is always live (e.g. right after swapping a piece), independent of the cache.
            if (itemId != _cachedItemId || gearIndex != _cachedGearIndex || equippedSig != _cachedEquippedSig)
            {
                _cachedItemId = itemId;
                _cachedGearIndex = gearIndex;
                _cachedEquippedSig = equippedSig;
                _cachedLines = BuildLines(itemId, gearIndex);
                _cachedHint = _cachedLines.Count == 0 ? NoTargetHint(itemId, gearIndex) : null;
            }
        }

        _showBisNow = showBis && (_cachedLines.Count > 0 || _cachedHint is not null);
        if ((!_showBisNow && _goalLines.Count == 0) || !TryGetDockPosition(out var position))
        {
            return;
        }

        DrawWindow(ui, position);
    }

    /// <summary>The window's <see cref="DrawLine"/> as plain toned lines, in the same order and tones, without what is worn.</summary>
    private void AddTextLines(List<(string, TooltipTone)> text, OverlayLine line)
    {
        const string indent = "    ";
        var (mark, tone) = Mark(line) switch
        {
            GearMark.Done => ("✓", TooltipTone.Good),
            GearMark.Partly => ("!", TooltipTone.Partly),
            _ => ("×", TooltipTone.Bad),
        };

        text.Add(($"{mark} {MainText(line)}", tone));

        // The target is a goal already: say so right under it (the operator, 2026-11-29).
        if (_goalMark(line.TargetItemId) is { } goal)
        {
            text.Add((indent + goal, TooltipTone.Accent));
        }

        if (line.HqMissing)
        {
            text.Add((indent + T(LocKeys.BisHqMissing), TooltipTone.Partly));
        }

        // What is worn is left out here, unlike in the window: in the game's tooltip the player is usually
        // hovering that very piece, so the line would only repeat the tooltip's own heading.
        if (line.Status is SlotMatch.ItemDiffers or SlotMatch.MissingCurrent)
        {
            text.Add((indent + (line.Owned ? T(LocKeys.BisOwned) : T(LocKeys.BisNotOwned)), line.Owned ? TooltipTone.Good : TooltipTone.Bad));
        }

        if (line.Wrong.Count > 0)
        {
            text.Add((indent + _localizer.Get(LocKeys.BisMateriaWrong, string.Join(", ", line.Wrong)), TooltipTone.Bad));
        }

        if (line.Missing.Count > 0)
        {
            var key = line.Status == SlotMatch.Match ? LocKeys.BisMateriaMissing : LocKeys.BisMateriaList;
            text.Add((indent + _localizer.Get(key, string.Join(", ", line.Missing)), line.Status == SlotMatch.Match ? TooltipTone.Partly : TooltipTone.Plain));
        }
    }

    private List<OverlayLine> BuildLines(int itemId, int gearIndex)
    {
        var lines = new List<OverlayLine>();
        if (gearIndex < 0 || _bis.TargetGearset(gearIndex) is not { } target)
        {
            return lines;
        }

        var slots = _gearSource.GetSlotsForItem(itemId);
        if (slots.Count == 0)
        {
            return lines;
        }

        // The pair is already established, by identity: TargetGearset resolved this target from the
        // live gearset's uid. Handing it to Compare would put that decision through a second pairing
        // step which cannot succeed here, because a target carrying a uid is looked up by uid and this
        // caller has no resolver to offer. Every slot then came back missing, and the tooltip marked
        // equipped gear as absent while the gear window, which does pass a resolver, showed it matching.
        var equipped = _gearSource.GetEquippedItems();
        if (equipped.Count == 0)
        {
            return lines; // nothing readable to compare against; say nothing rather than "all missing"
        }

        var comparison = BisComparer.CompareKnownPair(target, equipped, _bis.CraftTables);

        foreach (var slot in slots)
        {
            if (FindSlot(comparison, slot) is not { } slotComparison)
            {
                continue; // no BiS target for this slot
            }

            target.Items.TryGetValue(slot, out var targetItem);
            var source = targetItem?.Source ?? target.Source;
            var missing = slotComparison.MissingMateria.Select(_gearSource.GetItemName).ToList();
            var wrong = slotComparison.ExtraMateria.Select(_gearSource.GetItemName).ToList();
            string? equippedName = null;
            uint? equippedIlvl = null;
            if (slotComparison.CurrentItemId is { } currentId && currentId > 0)
            {
                equippedName = _gearSource.GetItemName(currentId);
                equippedIlvl = _gearSource.GetItemLevel(currentId);
            }

            lines.Add(new OverlayLine(
                slot,
                _gearSource.GetItemName(slotComparison.TargetItemId),
                _gearSource.GetItemLevel(slotComparison.TargetItemId),
                source,
                slotComparison.Status,
                equippedName,
                equippedIlvl,
                _gearSource.OwnsItem(slotComparison.TargetItemId),
                missing,
                wrong,
                slotComparison.TargetItemId,
                slotComparison.CurrentItemId ?? 0,
                slotComparison.HqMissing,
                targetItem?.Hq == true));
        }

        // Warm the sourcing cache for the targets (and the equipped piece, to spot a tome base) shown.
        if (_config.BisShowSourcing)
        {
            var ids = new List<long>();
            foreach (var l in lines.Where(l => !l.Owned))
            {
                if (l.TargetItemId > 0)
                {
                    ids.Add(l.TargetItemId);
                }

                if (l.EquippedItemId > 0)
                {
                    ids.Add(l.EquippedItemId);
                }
            }

            if (ids.Count > 0)
            {
                _ = _obtain.PrefetchAsync(ids, CancellationToken.None);
            }
        }

        return lines;
    }

    private static SlotComparison? FindSlot(GearsetComparison comparison, string slot)
    {
        foreach (var slotComparison in comparison.Slots)
        {
            if (slotComparison.Slot == slot)
            {
                return slotComparison;
            }
        }

        return null;
    }

    /// <summary>
    /// The window, its content drawn with ArsenalUI inside the host's frame scope, which also themes the window
    /// itself. The scope is opened only when there is something to show, so a frame without a hover costs nothing.
    /// </summary>
    private void DrawWindow(ArsenalUi ui, Vector2 position)
    {
        using var ar = ui.BeginFrame();
        ImGui.SetNextWindowPos(position);
        if (ImGui.Begin("##EorzeaArsenalBisOverlay", Flags))
        {
            if (_showBisNow)
            {
                ar.IconLabel(Header, FontAwesomeIcon.Gem, color: ar.Style.AccentText);
                ar.Divider();
                if (_cachedLines.Count > 0)
                {
                    foreach (var line in _cachedLines)
                    {
                        DrawLine(ar, line);
                    }
                }
                else if (_cachedHint is not null)
                {
                    ar.IconLabel(_cachedHint, FontAwesomeIcon.InfoCircle, color: ar.Style.Wait.Text);
                }
            }

            if (_goalLines.Count > 0)
            {
                if (_showBisNow)
                {
                    ar.Gap();
                }

                ar.IconLabel(GoalsHeader, FontAwesomeIcon.Bullseye, color: ar.Style.AccentText);
                ar.Divider();
                foreach (var line in _goalLines)
                {
                    DrawGoalLine(ar, line);
                }
            }

            _lastSize = ImGui.GetWindowSize();
        }

        ImGui.End();
    }

    /// <summary>A goal line in its tone: reached and missing with their state's icon, anything else as plain text.</summary>
    private static void DrawGoalLine(ArFrame ar, GoalHintLine line)
    {
        switch (line.Tone)
        {
            case GoalHintTone.Good:
                GearMarks.Line(ar, GearMark.Done, line.Text, wrap: false);
                break;
            case GoalHintTone.Missing:
                GearMarks.Line(ar, GearMark.Short, line.Text, wrap: false);
                break;
            default:
                ImGui.TextUnformatted(line.Text);
                break;
        }
    }

    /// <summary>The state of a line: right and complete, the right item with something off, or the wrong item or none.</summary>
    private static GearMark Mark(OverlayLine line)
    {
        var clean = line.Missing.Count == 0 && line.Wrong.Count == 0 && !line.HqMissing;

        // Item correct, only materia off: partly. Wrong or empty item: wrong.
        return line.Status switch
        {
            SlotMatch.Match when clean => GearMark.Done,
            SlotMatch.Match => GearMark.Partly,
            _ => GearMark.Wrong,
        };
    }

    private string MainText(OverlayLine line)
    {
        var slotName = _localizer.Get(SlotNames.LocKey(line.Slot));
        var source = SourceLabel(line.Source);
        var suffix = source is null ? string.Empty : $" · {source}";
        var hq = line.TargetHq ? $" {T(LocKeys.BisHq)}" : string.Empty;
        return $"{slotName}: {line.TargetName}{hq} · iLvl {line.TargetIlvl}{suffix}";
    }

    private void DrawLine(ArFrame ar, OverlayLine line)
    {
        GearMarks.Line(ar, Mark(line), MainText(line), wrap: false);

        ImGui.Indent(ar.Px(SubIndent));

        // The target is a goal already: say so right under it (the operator, 2026-11-29).
        if (_goalMark(line.TargetItemId) is { } goal)
        {
            ar.IconLabel(goal, FontAwesomeIcon.Bullseye, color: ar.Style.AccentText);
        }

        // The right piece in NQ where the target asks for HQ: not reached, and the only thing left to do.
        if (line.HqMissing)
        {
            GearMarks.Line(ar, GearMark.Partly, T(LocKeys.BisHqMissing), wrap: false);
        }

        if (line.Status == SlotMatch.ItemDiffers && line.EquippedName is not null)
        {
            var equipped = line.EquippedIlvl is { } ilvl ? $"{line.EquippedName} · iLvl {ilvl}" : line.EquippedName;
            ar.Caption(_localizer.Get(LocKeys.BisYouHave, equipped));
        }

        if (line.Status is SlotMatch.ItemDiffers or SlotMatch.MissingCurrent)
        {
            GearMarks.Line(ar, line.Owned ? GearMark.Done : GearMark.Wrong, line.Owned ? T(LocKeys.BisOwned) : T(LocKeys.BisNotOwned), wrap: false);

            // Not the right one and you do not own it yet: show how to get it, right on the hover.
            if (!line.Owned && _config.BisShowSourcing && _obtain.TryGet(line.TargetItemId, out var info) && info?.Routes is { Count: > 0 } routes)
            {
                _sourcing.Draw(ar, info.Source, routes, line.EquippedItemId, heading: false, full: false);
            }
        }

        // Wrong materia (equipped but not BiS): these need replacing.
        if (line.Wrong.Count > 0)
        {
            GearMarks.Line(ar, GearMark.Wrong, _localizer.Get(LocKeys.BisMateriaWrong, string.Join(", ", line.Wrong)), wrap: false);
        }

        // Missing materia: for a matching item these are what to socket ("Missing:"); for a
        // wrong/empty item they are the target item's materia ("Materia:").
        if (line.Missing.Count > 0)
        {
            var key = line.Status == SlotMatch.Match ? LocKeys.BisMateriaMissing : LocKeys.BisMateriaList;
            var text = _localizer.Get(key, string.Join(", ", line.Missing));
            if (line.Status == SlotMatch.Match)
            {
                GearMarks.Line(ar, GearMark.Partly, text, wrap: false);
            }
            else
            {
                ar.Caption(text);
            }
        }

        ImGui.Unindent(ar.Px(SubIndent));
    }

    /// <summary>
    /// When the current gearset has no BiS target at all, returns a hint (so hovering gear isn't a
    /// confusing silent no-op), but only once a fetch has actually completed, and only for
    /// equippable items. Returns <see langword="null"/> otherwise.
    /// </summary>
    private string? NoTargetHint(int itemId, int gearIndex)
    {
        if (gearIndex < 0 || _bis.TargetGearset(gearIndex) is not null || _gearSource.GetSlotsForItem(itemId).Count == 0)
        {
            return null;
        }

        return _bis.Status switch
        {
            BisFetchStatus.Forbidden => T(LocKeys.BisReconnect),
            BisFetchStatus.Ok or BisFetchStatus.Empty or BisFetchStatus.NotFound => _localizer.Get(LocKeys.BisNoTarget, gearIndex),
            _ => null, // not fetched yet / not connected → no stray hint
        };
    }

    private string? SourceLabel(string? source)
    {
        if (string.IsNullOrEmpty(source))
        {
            return null;
        }

        // Known values get a localized label; unknown values fall back to the raw value, so a new
        // API source still shows up (forward-compatible).
        var key = SourceNames.LocKey(source);
        return key is not null ? _localizer.Get(key) : char.ToUpperInvariant(source[0]) + source[1..];
    }

    /// <summary>
    /// Docks the overlay to the native <c>ItemDetail</c> addon: above it when there is room (else
    /// below), aligned to the edge nearest the cursor (right edge when the tooltip is left of the
    /// cursor, otherwise left edge), clamped on-screen. Returns <see langword="false"/> when no
    /// native tooltip is visible.
    /// </summary>
    private bool TryGetDockPosition(out Vector2 position)
    {
        position = default;

        var addon = _gameGui.GetAddonByName("ItemDetail", 1);
        if (addon.IsNull || !addon.IsVisible)
        {
            return false;
        }

        var anchor = addon.Position;
        var display = ImGui.GetIO().DisplaySize;

        var mouse = ImGui.GetMousePos();
        var tooltipLeftOfCursor = anchor.X + (addon.ScaledWidth * 0.5f) < mouse.X;
        var x = tooltipLeftOfCursor
            ? anchor.X + addon.ScaledWidth - _lastSize.X - FrameInset
            : anchor.X + FrameInset;

        var aboveY = anchor.Y - _lastSize.Y - Gap;
        var y = aboveY >= ScreenPadding ? aboveY : anchor.Y + addon.ScaledHeight + Gap;

        x = Math.Clamp(x, ScreenPadding, Math.Max(ScreenPadding, display.X - _lastSize.X - ScreenPadding));
        y = Math.Clamp(y, ScreenPadding, Math.Max(ScreenPadding, display.Y - _lastSize.Y - ScreenPadding));

        position = new Vector2(x, y);
        return true;
    }

    private readonly record struct OverlayLine(
        string Slot,
        string TargetName,
        uint TargetIlvl,
        string? Source,
        SlotMatch Status,
        string? EquippedName,
        uint? EquippedIlvl,
        bool Owned,
        IReadOnlyList<string> Missing,
        IReadOnlyList<string> Wrong,
        int TargetItemId,
        int EquippedItemId,
        bool HqMissing,
        bool TargetHq);
}
