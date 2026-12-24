using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Core;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The who-needs-what farm: who still needs what, and where it comes from (operator, 2.0 review). Per member and
/// set a folded section with the set at a glance under its title (job icon, BiS bar, what is left); unfolded only
/// the pieces that need something done, the finished ones and those only waiting to be put on folded into a line
/// each. A second view lists the drops by fight, with the slots' icons and the members' job icons.
/// </summary>
public sealed partial class TeamsPage
{
    private const float FarmTooltipWidth = 420f;

    // In unscaled pixels: the BiS bar of a set (as on Gear vs BiS), a job's icon beside it, a piece's icon on its
    // line.
    private const float FarmBarWidth = 280f;
    private const float FarmJobIconSize = 24f;
    private const float FarmItemIconSize = 20f;

    // 0 = by boss, 1 = by member. Not remembered: the boss view, the one for loot decisions, is where the tab
    // starts (operator, 2.0 review).
    private int _farmView;

    private void DrawFarm(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        Ensure(_farmSlot, team.Id.ToString(), ct => _teams.GetFarmAsync(team.Id, ct));
        if (_farmSlot.Loading)
        {
            Loading(ar);
            return;
        }

        if (_farmSlot.Error is { } err)
        {
            Error(ar, err);
            return;
        }

        var entries = _farmSlot.Value?.Data ?? [];
        if (entries.Count == 0)
        {
            ar.EmptyState(T(LocKeys.TeamsTabFarm), T(LocKeys.TeamsNoFarm), FontAwesomeIcon.Tractor);
            return;
        }

        // Enrich the farm (routes are chain-less here) with /gear/obtain so a Tome+ piece shows the
        // base step too. One prefetch per newly-seen target id; the service caches for the session.
        PrefetchFarmObtain(entries);

        var view = _farmView;
        if (ar.SegmentedControl("##farmview", ref view, [T(LocKeys.TeamsFarmByBoss), T(LocKeys.TeamsFarmByMember)]))
        {
            _farmView = view;
        }

        // What the marks of the lines below mean, with the marks themselves (2.0 review: the colours in words
        // explained nothing).
        ar.Space();
        ar.Legend(FarmLegend());
        ar.Space(Spacing.Section);

        // The main window's content scrolls; the list draws no scroll region of its own.
        var rows = entries.OrderByDescending(e => e.IsCore).Select(FarmRowOf).ToList();
        if (_farmView == 0)
        {
            DrawFarmByBoss(ar, rows);
            return;
        }

        foreach (var row in rows)
        {
            ImGui.PushID($"farm_{row.Entry.SharedBy}_{row.Entry.CharacterId}_{row.Entry.RosterEntryId}_{row.Entry.Job}_{row.Entry.Name}");
            DrawFarmEntry(ar, row);
            ImGui.PopID();
        }
    }

    /// <summary>
    /// The farm's marks: a cross for a piece still to get, a clock for one only waiting to be put on, a tick for one
    /// on BiS, in the colours the lines draw them in.
    /// </summary>
    private LegendEntry[] FarmLegend() =>
    [
        LegendEntry.FromState(BadgeState.Miss, T(LocKeys.TeamsFarmLegendMissing)),
        LegendEntry.FromState(BadgeState.Wait, T(LocKeys.TeamsFarmLegendEquip)),
        LegendEntry.FromState(BadgeState.Ok, T(LocKeys.TeamsFarmLegendOnBis)),
    ];

    /// <summary>What one member's set needs, sorted: the pieces still to get, those only to put on, those on BiS.</summary>
    private FarmRow FarmRowOf(FarmEntry entry)
    {
        var who = entry.CharacterName ?? entry.Member ?? "?";
        var job = JobName(entry.Job);
        var whoAndJob = string.IsNullOrEmpty(job) ? who : $"{who} · {job}";

        // The set's name only where it says something the job does not: a set named after its job said the job
        // twice ("DRK · Dunkelritter"), and an empty one left a stray "·" at the end.
        var title = SetNameAddsSomething(entry.Name, entry.Job) ? $"{whoAndJob} · {entry.Name!.Trim()}" : whoAndJob;

        // Only the player's own row may be measured against what the plugin can see. For everyone
        // else the requirement is shown, but never a have/need: see DrawMemberNeeds.
        var isSelf = _myCharacterId() is { } me && entry.CharacterId == me;
        if (entry.Target is not { Count: > 0 } target)
        {
            return new FarmRow(entry, whoAndJob, title, isSelf, false, [], [], []);
        }

        var onBis = target
            .Where(kv => kv.Value.Id != 0 && IsTargetWorn(entry, kv.Key, kv.Value.Id))
            .Select(kv => kv.Key)
            .OrderBy(_sourcing.SlotName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var notWorn = target
            .Where(kv => kv.Value.Id != 0 && !IsTargetWorn(entry, kv.Key, kv.Value.Id))
            .Select(kv =>
            {
                var (source, routes) = EnrichedSourcing(kv.Value);
                return new FarmPiece(kv.Key, kv.Value, source, routes, EquippedId(entry, kv.Key));
            })
            .OrderBy(p => SourcingView.SourceRank(p.Source))
            .ThenBy(p => _sourcing.SlotName(p.Slot), StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        // "Not worn" is not the same as "still to farm": a piece can be sitting in a bag, or the
        // team may have ticked it off. The server answers that per slot for everyone now; for the
        // player's own character the plugin can additionally see the bags themselves.
        if (isSelf)
        {
            PrefetchFarmHoldings(notWorn.Select(p => p.Item.Id));
        }

        var owned = notWorn.Where(p => HasPiece(entry, p.Slot, p.Item.Id, isSelf)).ToList();
        var missing = notWorn.Where(p => !HasPiece(entry, p.Slot, p.Item.Id, isSelf)).ToList();
        return new FarmRow(entry, whoAndJob, title, isSelf, true, missing, owned, onBis);
    }

    /// <summary>
    /// One member's set as a folded section, and under its title, folded or not, the set at a glance: the job's
    /// icon, a bar "6 von 11 auf BiS" as the set bars of Gear vs BiS, and what is left as markers ("1 fehlt",
    /// "2 nur anlegen", "BiS komplett"). The summary used to stand small at the heading's far right, where it got
    /// lost (2.0 review, round 2). Unfolded: what the missing pieces cost, a line per missing piece with its BiS
    /// item's icon, then one line each for the pieces only to put on and those already on BiS.
    /// </summary>
    private void DrawFarmEntry(ArFrame ar, FarmRow row)
    {
        var open = ar.Section(row.Title, defaultOpen: false);
        DrawFarmSummary(ar, row);
        if (!open || !row.HasTarget)
        {
            return;
        }

        ar.Space(Spacing.Item);

        if (row.Missing.Count > 0)
        {
            DrawMemberNeeds(ar, row.Missing, row.IsSelf);
            DrawFarmMissing(ar, row.Missing, row.IsSelf);
        }

        // The library's state lines carry the legend's very marks.
        if (row.Owned.Count > 0)
        {
            var slots = string.Join(", ", row.Owned.Select(p => _sourcing.SlotName(p.Slot)));
            ar.StateLine(BadgeState.Wait, _localizer.Get(row.IsSelf ? LocKeys.TeamsFarmJustEquip : LocKeys.TeamsFarmAlreadyHas, slots));
        }

        if (row.OnBis.Count > 0)
        {
            ar.StateLine(BadgeState.Ok, _localizer.Get(LocKeys.TeamsFarmOnBis, string.Join(", ", row.OnBis.Select(_sourcing.SlotName))));
        }

        ar.Gap();
    }

    /// <summary>
    /// A set at a glance: the job's icon, how many of its target pieces are worn as a bar with "x von y auf BiS"
    /// beside it, and what is left as markers in the legend's marks; "Ersatz" for a substitute.
    /// </summary>
    private void DrawFarmSummary(ArFrame ar, FarmRow row)
    {
        if (JobIcons.Of(row.Entry.Job?.Trim() ?? string.Empty) is { } jobIcon)
        {
            ar.GameIcon(jobIcon, FarmJobIconSize);
            ImGui.SameLine();
        }

        if (!row.HasTarget)
        {
            ar.RowText(T(LocKeys.TeamsTargetNone), ar.Style.TextMuted);
        }
        else
        {
            var total = row.Missing.Count + row.Owned.Count + row.OnBis.Count;
            ImGui.SetNextItemWidth(ar.Px(FarmBarWidth));
            ar.ProgressBar(
                total == 0 ? 1f : (float)row.OnBis.Count / total,
                _localizer.Get(LocKeys.TeamsFarmOnBisCount, row.OnBis.Count, total),
                _localizer.Get(LocKeys.TeamsFarmOnBisCount, total, total));

            if (row.Missing.Count > 0)
            {
                ImGui.SameLine();
                ar.Badge(_localizer.Get(row.Missing.Count == 1 ? LocKeys.TeamsFarmMissingOne : LocKeys.TeamsFarmMissingMany, row.Missing.Count), BadgeState.Miss, compact: true);
            }

            if (row.Owned.Count > 0)
            {
                ImGui.SameLine();
                ar.Badge(_localizer.Get(row.Owned.Count == 1 ? LocKeys.TeamsFarmEquipOne : LocKeys.TeamsFarmEquipMany, row.Owned.Count), BadgeState.Wait, compact: true);
            }

            if (row.Missing.Count == 0 && row.Owned.Count == 0)
            {
                ImGui.SameLine();
                ar.Badge(T(LocKeys.TeamsComplete), BadgeState.Ok, compact: true);
            }
        }

        if (!row.Entry.IsCore)
        {
            ImGui.SameLine();
            ar.Badge(T(LocKeys.TeamsSubstitute), BadgeState.Neutral, compact: true);
        }
    }

    /// <summary>
    /// The drops by fight, from what is already loaded: per fight who still needs which piece from it. Pieces
    /// whose way is not a drop (tomestones, crafting) are not listed here; the member view shows them.
    /// </summary>
    private void DrawFarmByBoss(ArFrame ar, List<FarmRow> rows)
    {
        var byFight = new SortedDictionary<string, List<(FarmRow Row, string Slot)>>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var row in rows)
        {
            foreach (var piece in row.Missing)
            {
                foreach (var fight in _sourcing.DropPlaces(piece.Source, piece.Routes))
                {
                    if (!byFight.TryGetValue(fight, out var list))
                    {
                        byFight[fight] = list = [];
                    }

                    list.Add((row, piece.Slot));
                }
            }
        }

        if (byFight.Count == 0)
        {
            ar.EmptyState(T(LocKeys.TeamsFarmByBoss), T(LocKeys.TeamsFarmNoDrops), FontAwesomeIcon.Dragon);
            return;
        }

        // The fight as a heading, under it a table: one row per piece somebody needs from it (the slot's own icon and
        // name), beside it everybody who needs that piece with the job's icon, so a loot decision in the fight is
        // one look (2.0 review, round 3).
        foreach (var (fight, needs) in byFight)
        {
            ImGui.PushID(fight);
            ar.Heading(fight);
            TableColumn[] columns =
            [
                new(T(LocKeys.TeamsFarmColPiece)) { Sortable = false, Fit = true },
                new(T(LocKeys.TeamsFarmColNeededBy), 3f) { Sortable = false },
            ];

            var sort = -1;
            var ascending = true;
            using (var table = ar.Table("##boss", columns, ref sort, ref ascending))
            {
                foreach (var slot in needs.GroupBy(n => n.Slot, StringComparer.Ordinal).OrderBy(g => DisplayIndex(g.Key)))
                {
                    table.Row();
                    using (table.CellContent())
                    {
                        if (SlotIcon(slot.Key) is > 0 and var icon)
                        {
                            ar.IconLabel(_sourcing.SlotName(slot.Key), gameIcon: icon);
                        }
                        else
                        {
                            ar.RowText(_sourcing.SlotName(slot.Key));
                        }
                    }

                    using (table.CellContent())
                    {
                        var first = true;
                        foreach (var member in slot.Select(n => n.Row).Distinct())
                        {
                            if (!first)
                            {
                                ar.GroupGap();
                            }

                            first = false;
                            var name = member.Entry.CharacterName ?? member.Entry.Member ?? "?";
                            if (JobIcons.Of(member.Entry.Job?.Trim() ?? string.Empty) is { } jobIcon)
                            {
                                ar.IconLabel(name, gameIcon: jobIcon);
                                ar.Tooltip(member.WhoAndJob);
                            }
                            else
                            {
                                ar.RowText(member.WhoAndJob);
                            }
                        }
                    }
                }
            }

            ImGui.PopID();
            ar.Gap();
        }
    }

    /// <summary>Where a slot stands in the character sheet's order; unknown slots last.</summary>
    private static int DisplayIndex(string slot)
    {
        var index = EorzeaArsenal.Gear.EquipmentSlots.DisplayOrder.ToList().IndexOf(slot);
        return index < 0 ? int.MaxValue : index;
    }

    /// <summary>A job's name in the player's language from its code, or the code where the library does not know it.</summary>
    private string JobName(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return string.Empty;
        }

        var job = ArsenalUI.Core.Game.Jobs.All.FirstOrDefault(j => string.Equals(j.Abbreviation, code.Trim(), StringComparison.OrdinalIgnoreCase));
        return job?.Name(_localizer.Language) ?? code.Trim();
    }

    /// <summary>Whether a set's name says more than its job: not empty, not the code, not the job's name in either language.</summary>
    private static bool SetNameAddsSomething(string? setName, string? code)
    {
        if (string.IsNullOrWhiteSpace(setName))
        {
            return false;
        }

        var name = setName.Trim();
        if (string.Equals(name, code?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var job = ArsenalUI.Core.Game.Jobs.All.FirstOrDefault(j => string.Equals(j.Abbreviation, code?.Trim(), StringComparison.OrdinalIgnoreCase));
        return job is null
            || (!string.Equals(name, job.NameEn, StringComparison.OrdinalIgnoreCase) && !string.Equals(name, job.NameDe, StringComparison.OrdinalIgnoreCase));
    }

    private static long EquippedId(FarmEntry entry, string slot) =>
        entry.Equipped is not null && entry.Equipped.TryGetValue(slot, out var eq) ? eq.Id : 0;

    /// <summary>
    /// Whether a slot's target piece is already being worn, using the shared slot rule so rings count
    /// as interchangeable: a swapped pair is not two missing rings.
    /// </summary>
    private static bool IsTargetWorn(FarmEntry entry, string slot, long targetItemId) =>
        SlotMatching.IsWorn(slot, targetItemId, s => EquippedId(entry, s));

    /// <summary>Warms the owned counts for a set's target pieces, so "already yours" can be told.</summary>
    private void PrefetchFarmHoldings(IEnumerable<long> itemIds)
    {
        var todo = itemIds.Where(id => id > 0 && !_holdings.TryGet(id, out _)).Distinct().ToList();
        if (todo.Count > 0)
        {
            _ = _holdings.PrefetchAsync(todo, CancellationToken.None);
        }
    }

    /// <summary>
    /// Whether the player holds a piece anywhere: server holdings (retainers included) or the live
    /// game count. Only ever asked about the player's own character.
    /// </summary>
    private bool OwnsPiece(long itemId) =>
        itemId > 0 && (_holdings.TryGet(itemId, out var stored) && stored > 0 || _world.OwnedCount((uint)itemId) > 0);

    /// <summary>
    /// Whether a member already has a slot's target piece, whether or not they are wearing it.
    /// </summary>
    /// <remarks>
    /// The server answers this for every member (worn, ticked off by the team, or marked as an
    /// upgraded tier): the fact that turns "eleven open" into the five the web tracker shows. For the
    /// player's own character the plugin adds what it can see itself: a piece bought since the last
    /// sync is in the bag before the server hears about it. An older server sends no such map, and
    /// then only the player's own row can be answered at all.
    /// </remarks>
    /// <param name="entry">The member's farm row.</param>
    /// <param name="slot">The contract slot key.</param>
    /// <param name="itemId">The slot's target item.</param>
    /// <param name="isSelf">Whether this row is the player's own character.</param>
    /// <returns><see langword="true"/> when the piece needs no farming.</returns>
    private bool HasPiece(FarmEntry entry, string slot, long itemId, bool isSelf) =>
        (entry.Owned is { } owned && owned.TryGetValue(slot, out var held) && held)
        || (isSelf && OwnsPiece(itemId));

    /// <summary>The (source, routes) a farm piece renders from: the chain-complete obtain data when it
    /// has loaded, else the farm's own chain-less routes as a fallback.</summary>
    private (string? Source, List<FarmRoute>? Routes) EnrichedSourcing(FarmSlot item) =>
        _obtain.TryGet(item.Id, out var info) && info?.Routes is { Count: > 0 }
            ? (info.Source ?? item.Source, info.Routes)
            : (item.Source, item.Routes);

    private void PrefetchFarmObtain(List<FarmEntry> entries)
    {
        var ids = new List<long>();
        foreach (var entry in entries)
        {
            foreach (var kv in entry.Target ?? [])
            {
                if (kv.Value.Id > 0 && _farmObtainRequested.Add(kv.Value.Id))
                {
                    ids.Add(kv.Value.Id);
                }
            }

            // Also the equipped pieces, so an equipped tome base can be recognised per member.
            foreach (var kv in entry.Equipped ?? [])
            {
                if (kv.Value.Id > 0 && _farmObtainRequested.Add(kv.Value.Id))
                {
                    ids.Add(kv.Value.Id);
                }
            }
        }

        if (ids.Count > 0)
        {
            _ = _obtain.PrefetchAsync(ids, CancellationToken.None);
        }
    }

    /// <summary>
    /// The line over a member's missing pieces: what they cost in materials and tokens.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="missing">The member's still-missing pieces.</param>
    /// <param name="isSelf">
    /// Whether this row is the player's own character. Only then is the cost measured against what is
    /// held: the plugin can see nobody else's bags, retainers or tomestones, so for a teammate it
    /// states the full requirement instead of subtracting the player's own stock from it.
    /// </param>
    private void DrawMemberNeeds(ArFrame ar, List<FarmPiece> missing, bool isSelf)
    {
        // Sum the farmable cost items (materials + tokens, not the tier's tomestone) across every piece.
        var needed = new Dictionary<long, (string Name, int Count)>();
        foreach (var piece in missing)
        {
            CollectNeeds(SourcingView.PrimaryRoute(piece.Source, piece.Routes), needed, piece.Equipped, isSelf, depth: 0);
        }

        if (isSelf)
        {
            _ = _holdings.PrefetchAsync(needed.Keys, CancellationToken.None);
        }

        var parts = new List<string>();
        foreach (var (itemId, entry) in needed)
        {
            var name = _world.LocalizedItemName(itemId) ?? entry.Name;
            if (!isSelf)
            {
                parts.Add($"{name} · {GearCounts.Needed(_localizer, (int)entry.Count)}");
                continue;
            }

            var have = Math.Max(
                _holdings.TryGet(itemId, out var h) ? h : 0,
                _world.OwnedCount((uint)itemId));
            var shortBy = entry.Count - have;
            if (shortBy > 0)
            {
                parts.Add($"{name} · {GearCounts.Of(_localizer, (int)have, (int)entry.Count)}");
            }
        }

        if (parts.Count == 0)
        {
            return;
        }

        // Word it as the set's requirement, not as their shortfall. The numbers are identical for
        // everyone; what differs is the stock, and that is exactly what cannot be seen here: saying
        // "still missing" about a teammate would be a claim the plugin has no basis for. Why, behind the "?".
        var list = string.Join(", ", parts);
        if (isSelf)
        {
            ar.Paragraph(list, ar.Style.TextMuted);
            return;
        }

        ar.Caption($"{T(LocKeys.TeamsNeedsRequires)}: {list}");
        ImGui.SameLine();
        ar.HelpMarker(T(LocKeys.TeamsStockUnknown));
    }

    /// <summary>
    /// Adds up what a way costs, the ways of the pieces handed in included. A base the steps below call "Base
    /// owned" costs nothing any more.
    /// </summary>
    private void CollectNeeds(FarmRoute? route, Dictionary<long, (string Name, int Count)> into, long equipped, bool isSelf, int depth)
    {
        if (route is null || depth > 2)
        {
            return;
        }

        foreach (var cost in route.Cost ?? [])
        {
            if (string.Equals(cost.Role, "material", StringComparison.Ordinal) || string.Equals(cost.Role, "token", StringComparison.Ordinal))
            {
                if (cost.Id is { } id && id > 0)
                {
                    var name = cost.Name ?? $"#{id}";
                    var prev = into.TryGetValue(id, out var e) ? e.Count : 0;
                    into[id] = (name, prev + cost.Count);
                }
            }
            else if (string.Equals(cost.Role, "piece", StringComparison.Ordinal)
                && cost.Chain is { Count: > 0 } chain
                && !_sourcing.HasBase(cost, equipped, isSelf))
            {
                CollectNeeds(SourcingView.PrimaryRoute(cost.Acq, chain), into, 0, isSelf, depth + 1);
            }
        }
    }

    /// <summary>
    /// The still-missing pieces, one line each: the legend's cross and the slot, the BiS item's icon (its name on
    /// hover), where it comes from in small text, and the steps to get it (every way on hover).
    /// </summary>
    /// <remarks>
    /// Columns by position rather than <c>ar.Table</c>: the steps cell has its hover and a right-click menu on
    /// it, which a library row (itself a clickable item) would swallow. The columns are as wide as their longest
    /// text and a section step apart; the steps take the room left and wrap in it, so the page never scrolls
    /// sideways (2.0 review, round 4).
    /// </remarks>
    private void DrawFarmMissing(ArFrame ar, List<FarmPiece> missing, bool isSelf)
    {
        var left = ImGui.GetCursorPosX();
        var step = ar.Px(ar.Style.SpaceSection);
        var mark = (ImGui.GetTextLineHeight() * 0.85f) + ar.Px(ar.Style.SpaceUnit * 2f);
        var icon = left + mark + missing.Max(p => ImGui.CalcTextSize(_sourcing.SlotName(p.Slot)).X) + step;
        var source = icon + ar.Px(FarmItemIconSize) + step;
        float sourceWidth;
        using (ar.Font(FontRole.Small))
        {
            sourceWidth = missing.Max(p => ImGui.CalcTextSize(_sourcing.SourceLabel(p.Source)).X);
        }

        var how = source + sourceWidth + step;
        foreach (var piece in missing)
        {
            ImGui.PushID(piece.Slot);
            ar.StateLine(BadgeState.Miss, _sourcing.SlotName(piece.Slot));
            if (ItemIcon(piece.Item.Id) is > 0 and var itemIcon)
            {
                ImGui.SameLine(icon);
                ar.GameIcon(itemIcon, FarmItemIconSize);
                if (_world.LocalizedItemName(piece.Item.Id) is { } itemName)
                {
                    ar.Tooltip(itemName);
                }
            }

            ImGui.SameLine(source);
            ar.Caption(_sourcing.SourceLabel(piece.Source));
            ImGui.SameLine(how);
            var rightClicked = DrawFarmHow(ar, piece, isSelf);

            // Right-click the piece: pin its vendor on the map (when the route has one) and the goal entries,
            // as the game's context menu offers them. Opened only where at least one of them applies.
            var mapTarget = _sourcing.HasMapTarget(piece.Routes);
            if (rightClicked && (mapTarget || _goalActions.HasEntries(piece.Item.Id)))
            {
                ImGui.OpenPopup("##farmctx");
            }

            if (ar.BeginMenu("##farmctx"))
            {
                _sourcing.DrawMapMenuItem(ar, piece.Routes);
                _goalActions.DrawMenuItems(ar, piece.Item.Id, separatorFirst: mapTarget);
                ar.EndMenu();
            }

            ImGui.PopID();
        }
    }

    /// <summary>
    /// The "how to get it" cell: the steps, wrapped within the room left on the line, every way in the library's
    /// sourcing steps on hover. One group, so the hover and the right-click cover every line of it.
    /// </summary>
    /// <returns>Whether the cell was right-clicked, read before the hover opens a tooltip window.</returns>
    private bool DrawFarmHow(ArFrame ar, FarmPiece piece, bool isSelf)
    {
        ImGui.BeginGroup();
        _sourcing.DrawCompact(ar, piece.Source, piece.Routes, piece.Equipped, isSelf);
        ImGui.EndGroup();
        var rightClicked = ImGui.IsItemClicked(ImGuiMouseButton.Right);

        // The library's themed tooltip; its sourcing steps keep their least width in it by themselves.
        if (piece.Routes is { Count: > 0 } routes && ar.BeginRichTooltip(FarmTooltipWidth))
        {
            _sourcing.Draw(ar, piece.Source, routes, piece.Equipped, ownershipKnown: isSelf);
            ar.EndRichTooltip();
        }

        return rightClicked;
    }

    /// <summary>One piece of a set that is not worn: its slot, its target, where it comes from and what is worn now.</summary>
    private sealed record FarmPiece(string Slot, FarmSlot Item, string? Source, List<FarmRoute>? Routes, long Equipped);

    /// <summary>One member's set in the farm, worked out once per frame from the server's row.</summary>
    private sealed record FarmRow(
        FarmEntry Entry,
        string WhoAndJob,
        string Title,
        bool IsSelf,
        bool HasTarget,
        List<FarmPiece> Missing,
        List<FarmPiece> Owned,
        List<string> OnBis);
}
