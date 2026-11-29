using System.Numerics;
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

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// A safe, additive hover overlay. When the user hovers an equippable item, it looks up the BiS
/// target for that item's <b>slot</b> in the currently selected gearset and shows: the target
/// item name, the target materia (what to socket), whether you own the target, and how your
/// equipped piece compares. It is a styled window docked to the native item tooltip (above it, or
/// below when there is no room; on the cursor side), and never touches the native tooltip — so it
/// cannot crash the client and is patch-stable (P2/P6). Registered on the UI draw loop.
/// </summary>
public sealed class BisTooltip
{
    private const float FrameInset = 26f;
    private const float Gap = 1f;
    private const float ScreenPadding = 4f;
    private const string Indent = "    ";

    private static readonly Vector4 Accent = new(0.62f, 0.82f, 1f, 1f);
    private static readonly Vector4 Muted = new(0.78f, 0.80f, 0.85f, 1f);
    private static readonly Vector4 Green = new(0.45f, 0.82f, 0.45f, 1f);
    private static readonly Vector4 Red = new(0.92f, 0.45f, 0.45f, 1f);
    private static readonly Vector4 Orange = new(0.96f, 0.62f, 0.22f, 1f);
    private static readonly Vector4 Yellow = new(0.95f, 0.82f, 0.35f, 1f);
    private static readonly Vector4 Background = new(0.08f, 0.09f, 0.12f, 0.96f);

    private const ImGuiWindowFlags Flags =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav |
        ImGuiWindowFlags.AlwaysAutoResize;

    private readonly PluginConfig _config;
    private readonly Localizer _localizer;
    private readonly IGameGui _gameGui;
    private readonly BisService _bis;
    private readonly GameGearSource _gearSource;
    private readonly ObtainService _obtain;
    private readonly SourcingView _sourcing;
    private readonly ILog _log;

    private static readonly CharacterDto LiveCharacter = new()
    {
        Name = string.Empty,
        World = string.Empty,
        CidHash = new string('0', 64),
    };

    private Vector2 _lastSize = new(260f, 90f);
    private int _cachedItemId = -1;
    private int _cachedGearIndex = -2;
    private ulong _cachedEquippedSig;
    private List<OverlayLine> _cachedLines = [];
    private string? _cachedHint;
    private readonly Func<long, IReadOnlyList<GoalHintLine>> _goalHints;
    private readonly Func<long, string?> _goalMark;
    private IReadOnlyList<GoalHintLine> _goalLines = [];
    private bool _showBisNow;

    /// <summary>Creates the overlay.</summary>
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
    public BisTooltip(PluginConfig config, Localizer localizer, IGameGui gameGui, BisService bis, GameGearSource gearSource, ObtainService obtain, IWorldActions world, HoldingsService holdings, ILog log, Func<long, IReadOnlyList<GoalHintLine>> goalHints, Func<long, string?> goalMark)
    {
        _config = config;
        _localizer = localizer;
        _gameGui = gameGui;
        _bis = bis;
        _gearSource = gearSource;
        _obtain = obtain;
        _sourcing = new SourcingView(localizer, world, obtain, holdings);
        _log = log;
        _goalHints = goalHints;
        _goalMark = goalMark;
    }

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

    private void DrawInternal()
    {
        if (!_config.Enabled || _config.BisPlacement == BisTooltipPlacement.Tooltip)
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

            // Recompute when the hovered item, the gearset, or the worn gear changes — so the
            // comparison is always live (e.g. right after swapping a piece), independent of the cache.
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

        DrawWindow(position);
    }

    /// <summary>The colour of a goal line, the same palette as the BiS lines (so the game's tooltip maps it too).</summary>
    /// <param name="tone">The line's tone.</param>
    /// <returns>The colour.</returns>
    public static Vector4 ColorOf(GoalHintTone tone) => tone switch
    {
        GoalHintTone.Good => Green,
        GoalHintTone.Missing => Orange,
        _ => Muted,
    };

    /// <summary>The goal lines for the hovered item, for the game's tooltip. Framework thread.</summary>
    /// <returns>The lines, empty when the item is neither a goal nor a cost of one.</returns>
    public IReadOnlyList<GoalHintLine> GoalLinesForHovered()
    {
        var raw = _gameGui.HoveredItem;
        return raw is 0 or > uint.MaxValue ? [] : _goalHints(ItemIdNormalizer.Normalize((uint)raw));
    }

    /// <summary>The heading of the goals block, the same in the window and in the game's tooltip.</summary>
    public string GoalsHeader => T(LocKeys.GoalTooltipHeader);

    /// <summary>The heading of the BiS block, the same in the window and in the game's tooltip.</summary>
    public string Header => T(LocKeys.BisTooltipHeader);

    /// <summary>
    /// The short form for the game's own tooltip: what the window says for the hovered item, as coloured
    /// lines of text without icons and without the sourcing chain, which needs the window's room.
    /// </summary>
    /// <returns>The lines, empty when there is nothing to say for this item. Framework thread.</returns>
    public IReadOnlyList<(string Text, Vector4 Color)> TooltipLines()
    {
        var raw = _gameGui.HoveredItem;
        if (raw is 0 or > uint.MaxValue)
        {
            return [];
        }

        var itemId = ItemIdNormalizer.Normalize((uint)raw);
        var gearIndex = _gearSource.GetCurrentGearsetIndex();
        var lines = BuildLines(itemId, gearIndex);
        var text = new List<(string, Vector4)>();
        if (lines.Count == 0)
        {
            if (NoTargetHint(itemId, gearIndex) is { } hint)
            {
                text.Add((hint, Yellow));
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
    /// <param name="color">The window's colour of the line.</param>
    /// <returns>The <c>UIColor</c> row for the game's tooltip.</returns>
    public static uint? GameTooltipColor(Vector4 color) =>
        color == Green ? 45u
        : color == Red ? 508u
        : color == Orange ? 32u
        : color == Yellow ? 25u
        : color == Accent ? 37u
        : null;

    /// <summary>The colour of the heading in the window, for <see cref="GameTooltipColor"/>.</summary>
    public static Vector4 HeaderColor => Accent;

    /// <summary>The window's <see cref="DrawLine"/> as plain coloured lines, in the same order and colours, without what is worn.</summary>
    private void AddTextLines(List<(string, Vector4)> text, OverlayLine line)
    {
        var clean = line.Missing.Count == 0 && line.Wrong.Count == 0 && !line.HqMissing;
        var (mark, color) = line.Status switch
        {
            SlotMatch.Match when clean => ("✓", Green),
            SlotMatch.Match => ("!", Orange),
            _ => ("×", Red),
        };

        var slotName = _localizer.Get(SlotNames.LocKey(line.Slot));
        var source = SourceLabel(line.Source);
        var suffix = source is null ? string.Empty : $" · {source}";
        var hq = line.TargetHq ? $" {T(LocKeys.BisHq)}" : string.Empty;
        text.Add(($"{mark} {slotName}: {line.TargetName}{hq} · iLvl {line.TargetIlvl}{suffix}", color));

        // The target is a goal already: say so right under it (the operator, 2026-11-29).
        if (_goalMark(line.TargetItemId) is { } goal)
        {
            text.Add((Indent + goal, Accent));
        }

        if (line.HqMissing)
        {
            text.Add((Indent + T(LocKeys.BisHqMissing), Orange));
        }

        // What is worn is left out here, unlike in the window: in the game's tooltip the player is usually
        // hovering that very piece, so the line would only repeat the tooltip's own heading.
        if (line.Status is SlotMatch.ItemDiffers or SlotMatch.MissingCurrent)
        {
            text.Add((Indent + (line.Owned ? T(LocKeys.BisOwned) : T(LocKeys.BisNotOwned)), line.Owned ? Green : Red));
        }

        if (line.Wrong.Count > 0)
        {
            text.Add((Indent + _localizer.Get(LocKeys.BisMateriaWrong, string.Join(", ", line.Wrong)), Red));
        }

        if (line.Missing.Count > 0)
        {
            var key = line.Status == SlotMatch.Match ? LocKeys.BisMateriaMissing : LocKeys.BisMateriaList;
            text.Add((Indent + _localizer.Get(key, string.Join(", ", line.Missing)), line.Status == SlotMatch.Match ? Orange : Muted));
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

    private void DrawWindow(Vector2 position)
    {
        ImGui.SetNextWindowPos(position);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 7f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(11f, 9f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1.5f);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Background);
        ImGui.PushStyleColor(ImGuiCol.Border, Accent);

        if (ImGui.Begin("##EorzeaArsenalBisOverlay", Flags))
        {
            if (_showBisNow)
            {
                IconText(FontAwesomeIcon.Gem, Accent, T(LocKeys.BisTooltipHeader));
                ImGui.Separator();
                if (_cachedLines.Count > 0)
                {
                    foreach (var line in _cachedLines)
                    {
                        DrawLine(line);
                    }
                }
                else if (_cachedHint is not null)
                {
                    ImGui.TextColored(Yellow, _cachedHint);
                }
            }

            if (_goalLines.Count > 0)
            {
                if (_showBisNow)
                {
                    ImGui.Spacing();
                }

                IconText(FontAwesomeIcon.Bullseye, Accent, GoalsHeader);
                ImGui.Separator();
                foreach (var line in _goalLines)
                {
                    ImGui.TextColored(ColorOf(line.Tone), line.Text);
                }
            }

            _lastSize = ImGui.GetWindowSize();
        }

        ImGui.End();
        ImGui.PopStyleColor(2);
        ImGui.PopStyleVar(3);
    }

    private void DrawLine(OverlayLine line)
    {
        var clean = line.Missing.Count == 0 && line.Wrong.Count == 0 && !line.HqMissing;
        var (icon, color) = line.Status switch
        {
            SlotMatch.Match when clean => (FontAwesomeIcon.Check, Green),
            // Item correct, only materia off → orange warning; wrong/empty item → red.
            SlotMatch.Match => (FontAwesomeIcon.ExclamationTriangle, Orange),
            SlotMatch.ItemDiffers => (FontAwesomeIcon.Times, Red),
            _ => (FontAwesomeIcon.Times, Red),
        };

        var slotName = _localizer.Get(SlotNames.LocKey(line.Slot));
        var source = SourceLabel(line.Source);
        var suffix = source is null ? string.Empty : $" · {source}";
        var hq = line.TargetHq ? $" {T(LocKeys.BisHq)}" : string.Empty;
        IconText(icon, color, $"{slotName}: {line.TargetName}{hq} · iLvl {line.TargetIlvl}{suffix}");

        // The target is a goal already: say so right under it (the operator, 2026-11-29).
        if (_goalMark(line.TargetItemId) is { } goal)
        {
            ImGui.TextColored(Accent, Indent + goal);
        }

        // The right piece in NQ where the target asks for HQ: not reached, and the only thing left to do.
        if (line.HqMissing)
        {
            ImGui.TextColored(Orange, Indent + T(LocKeys.BisHqMissing));
        }

        if (line.Status == SlotMatch.ItemDiffers && line.EquippedName is not null)
        {
            var equipped = line.EquippedIlvl is { } ilvl ? $"{line.EquippedName} · iLvl {ilvl}" : line.EquippedName;
            ImGui.TextColored(Muted, Indent + _localizer.Get(LocKeys.BisYouHave, equipped));
        }

        if (line.Status is SlotMatch.ItemDiffers or SlotMatch.MissingCurrent)
        {
            ImGui.TextColored(line.Owned ? Green : Red, Indent + (line.Owned ? T(LocKeys.BisOwned) : T(LocKeys.BisNotOwned)));

            // Not the right one and you do not own it yet → show how to get it, right on the hover.
            if (!line.Owned && _config.BisShowSourcing && _obtain.TryGet(line.TargetItemId, out var info) && info?.Routes is { Count: > 0 } routes)
            {
                ImGui.Indent();
                _sourcing.DrawInline(info.Source, routes, line.EquippedItemId);
                ImGui.Unindent();
            }
        }

        // Wrong materia (equipped but not BiS) in red — these need replacing.
        if (line.Wrong.Count > 0)
        {
            ImGui.TextColored(Red, Indent + _localizer.Get(LocKeys.BisMateriaWrong, string.Join(", ", line.Wrong)));
        }

        // Missing materia: for a matching item these are what to socket ("Missing:"); for a
        // wrong/empty item they are the target item's materia ("Materia:").
        if (line.Missing.Count > 0)
        {
            var key = line.Status == SlotMatch.Match ? LocKeys.BisMateriaMissing : LocKeys.BisMateriaList;
            var lineColor = line.Status == SlotMatch.Match ? Orange : Muted;
            ImGui.TextColored(lineColor, Indent + _localizer.Get(key, string.Join(", ", line.Missing)));
        }
    }

    /// <summary>
    /// When the current gearset has no BiS target at all, returns a hint (so hovering gear isn't a
    /// confusing silent no-op) — but only once a fetch has actually completed, and only for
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

    private static void IconText(FontAwesomeIcon icon, Vector4 color, string text)
    {
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.TextColored(color, icon.ToIconString());
        ImGui.PopFont();
        ImGui.SameLine();
        ImGui.TextColored(color, text);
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
