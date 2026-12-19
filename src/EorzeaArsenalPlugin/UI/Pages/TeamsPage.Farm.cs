using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>The who-needs-what farm: per member and set, what is still to get and how.</summary>
public sealed partial class TeamsPage
{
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

        // The colours of the steps mean the same thing here as everywhere else in the plugin, but a farm row
        // mixes your own character with other people's, so say once what they stand for.
        ar.Paragraph(T(LocKeys.TeamsFarmLegend), ar.Style.TextMuted);
        ar.Divider();

        // The main window's content scrolls; the list draws no scroll region of its own.
        foreach (var entry in entries.OrderByDescending(e => e.IsCore))
        {
            ImGui.PushID($"farm_{entry.SharedBy}_{entry.CharacterId}_{entry.Job}");
            DrawFarmEntry(ar, entry);
            ImGui.PopID();
            ar.Divider();
        }
    }

    private void DrawFarmEntry(ArFrame ar, FarmEntry entry)
    {
        var who = entry.CharacterName ?? entry.Member ?? "?";
        ar.Badge(entry.IsCore ? T(LocKeys.TeamsCore) : T(LocKeys.TeamsSubstitute), BadgeState.Neutral, compact: true);
        ImGui.SameLine();
        ImGui.TextUnformatted($"{who}  ·  {entry.Job}  ·  {entry.Name}");

        if (entry.Target is not { Count: > 0 } target)
        {
            ar.Caption(T(LocKeys.TeamsTargetNone));
            return;
        }

        // Only the player's own row may be measured against what the plugin can see. For everyone
        // else the requirement is shown, but never a have/need: see DrawMemberNeeds.
        var isSelf = _myCharacterId() is { } me && entry.CharacterId == me;

        var notWorn = target
            .Where(kv => kv.Value.Id != 0 && !IsTargetWorn(entry, kv.Key, kv.Value.Id))
            .Select(kv => (Slot: kv.Key, Item: kv.Value, Sourcing: EnrichedSourcing(kv.Value), Equipped: EquippedId(entry, kv.Key)))
            .OrderBy(m => SourcingView.SourceRank(m.Sourcing.Source))
            .ThenBy(m => _sourcing.SlotName(m.Slot), StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        // "Not worn" is not the same as "still to farm": a piece can be sitting in a bag, or the
        // team may have ticked it off. The server answers that per slot for everyone now; for the
        // player's own character the plugin can additionally see the bags themselves.
        if (isSelf)
        {
            PrefetchFarmHoldings(notWorn.Select(m => m.Item.Id));
        }

        var owned = notWorn.Where(m => HasPiece(entry, m.Slot, m.Item.Id, isSelf)).ToList();
        var missing = notWorn.Where(m => !HasPiece(entry, m.Slot, m.Item.Id, isSelf)).ToList();

        if (missing.Count == 0 && owned.Count == 0)
        {
            ar.Badge(T(LocKeys.TeamsComplete), BadgeState.Ok, compact: true);
            return;
        }

        DrawMemberNeeds(ar, missing, owned.Count, isSelf);
        DrawFarmMissing(ar, missing, owned, isSelf);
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
    /// The one-line summary under a member: how many pieces are still missing and what they cost in
    /// materials and tokens.
    /// </summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="missing">The member's still-missing pieces.</param>
    /// <param name="ownedCount">Pieces already owned and only waiting to be put on (own character only).</param>
    /// <param name="isSelf">
    /// Whether this row is the player's own character. Only then is the cost measured against what is
    /// held: the plugin can see nobody else's bags, retainers or tomestones, so for a teammate it
    /// states the full requirement instead of subtracting the player's own stock from it.
    /// </param>
    private void DrawMemberNeeds(
        ArFrame ar,
        List<(string Slot, FarmSlot Item, (string? Source, List<FarmRoute>? Routes) Sourcing, long Equipped)> missing,
        int ownedCount,
        bool isSelf)
    {
        // Sum the farmable cost items (materials + tokens, not the tier's tomestone) across every piece.
        var needed = new Dictionary<long, (string Name, int Count)>();
        foreach (var m in missing)
        {
            var primary = SourcingView.PrimaryRoute(m.Sourcing.Source, m.Sourcing.Routes);
            CollectNeeds(primary, needed, depth: 0);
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
                parts.Add($"{entry.Count}× {name}");
                continue;
            }

            var have = Math.Max(
                _holdings.TryGet(itemId, out var h) ? h : 0,
                _world.OwnedCount((uint)itemId));
            var shortBy = entry.Count - have;
            if (shortBy > 0)
            {
                parts.Add($"{shortBy}× {name}");
            }
        }

        ar.Badge($"{T(LocKeys.TeamsMissing)}: {missing.Count}", BadgeState.Wait, compact: true);
        if (ownedCount > 0)
        {
            ImGui.SameLine();
            ar.Badge(_localizer.Get(LocKeys.TeamsFarmJustEquipCount, ownedCount), BadgeState.Ok, compact: true);
        }

        if (parts.Count == 0)
        {
            return;
        }

        // Word it as the set's requirement, not as their shortfall. The numbers are identical for
        // everyone; what differs is the stock, and that is exactly what cannot be seen here: saying
        // "still missing" about a teammate would be a claim the plugin has no basis for.
        var label = isSelf ? string.Empty : $"{T(LocKeys.TeamsNeedsRequires)} ";
        var stock = isSelf ? string.Empty : $" ({T(LocKeys.TeamsStockUnknown)})";

        // Wrapped: a set needing tomestones, twine and glaze ran out of the window on one line.
        ar.Paragraph($"{label}{string.Join(", ", parts)}{stock}", ar.Style.TextMuted);
    }

    private static void CollectNeeds(FarmRoute? route, Dictionary<long, (string Name, int Count)> into, int depth)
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
            else if (string.Equals(cost.Role, "piece", StringComparison.Ordinal) && cost.Chain is { Count: > 0 } chain)
            {
                CollectNeeds(SourcingView.PrimaryRoute(cost.Acq, chain), into, depth + 1);
            }
        }
    }

    /// <summary>Renders the still-missing pieces as slot, source and steps in three columns (R8: display only).</summary>
    /// <param name="ar">The frame scope.</param>
    /// <param name="missing">Pieces still to get.</param>
    /// <param name="owned">Pieces already held, listed apart because they need no farming at all.</param>
    /// <param name="isSelf">Whether this row is the player's own character (only then may stock be judged).</param>
    /// <remarks>
    /// Columns by position rather than <c>ar.Table</c>: the steps cell is drawn by the shared sourcing view, with
    /// its hover and a right-click menu on it, which a library row (itself a clickable item) would swallow.
    /// </remarks>
    private void DrawFarmMissing(
        ArFrame ar,
        List<(string Slot, FarmSlot Item, (string? Source, List<FarmRoute>? Routes) Sourcing, long Equipped)> missing,
        List<(string Slot, FarmSlot Item, (string? Source, List<FarmRoute>? Routes) Sourcing, long Equipped)> owned,
        bool isSelf)
    {
        var left = ImGui.GetCursorPosX();
        var source = left + ar.Px(140f);
        var how = source + ar.Px(110f);
        ar.Caption(T(LocKeys.TeamsFarmColSlot));
        ImGui.SameLine(source);
        ar.Caption(T(LocKeys.TeamsFarmColSource));
        ImGui.SameLine(how);
        ar.Caption(T(LocKeys.TeamsFarmColHow));

        // Pieces already in a bag come first and say so: sending someone farming for something
        // they own is the one wrong answer this list can give.
        foreach (var (slot, _, sourcing, _) in owned)
        {
            ImGui.PushID($"own_{slot}");
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(_sourcing.SlotName(slot));
            ImGui.SameLine(source);
            ar.Badge(_sourcing.SourceBadge(sourcing.Source).Label, BadgeState.Neutral, compact: true);
            ImGui.SameLine(how);
            ar.Badge(T(isSelf ? LocKeys.TeamsFarmJustEquip : LocKeys.TeamsFarmAlreadyHas), BadgeState.Ok, compact: true);
            ImGui.PopID();
        }

        foreach (var (slot, item, sourcing, equipped) in missing)
        {
            ImGui.PushID(slot);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(_sourcing.SlotName(slot));
            ImGui.SameLine(source);
            ar.Badge(_sourcing.SourceBadge(sourcing.Source).Label, BadgeState.Neutral, compact: true);
            ImGui.SameLine(how);
            DrawFarmHow(sourcing.Source, sourcing.Routes, equipped, isSelf);

            // Right-click the piece: pin its vendor on the map (when the route has one) and the goal entries,
            // as the game's context menu offers them. Opened only where at least one of them applies.
            var mapTarget = _sourcing.HasMapTarget(sourcing.Routes);
            if (ImGui.IsItemClicked(ImGuiMouseButton.Right) && (mapTarget || _goalActions.HasEntries(item.Id)))
            {
                ImGui.OpenPopup("##farmctx");
            }

            if (ar.BeginMenu("##farmctx"))
            {
                _sourcing.DrawMapMenuItem(sourcing.Routes);
                _goalActions.DrawMenuItems(item.Id, separatorFirst: mapTarget);
                ar.EndMenu();
            }

            ImGui.PopID();
        }
    }

    /// <summary>The "how to get it" cell: the steps in one line, the full checklist on hover.</summary>
    private void DrawFarmHow(string? source, List<FarmRoute>? routes, long equippedItemId, bool isSelf)
    {
        ImGui.BeginGroup();
        _sourcing.DrawCompact(source, routes, equippedItemId, isSelf);
        ImGui.EndGroup();

        if (routes is { Count: > 0 } && ImGui.IsItemHovered())
        {
            _sourcing.DrawTooltip(source, routes, equippedItemId, isSelf);
        }
    }
}
