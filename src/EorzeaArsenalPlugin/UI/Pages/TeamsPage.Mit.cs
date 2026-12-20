using System.Globalization;
using System.Text;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Utility;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Configuration;
using LuminaAction = Lumina.Excel.Sheets.Action;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The mit cheat sheet: per plan its mechanics and each job's planned cooldowns on one time axis, the phases one
/// after the other (each counts from its own start, as the server's times do), their names on the library's phase
/// boundaries. Job, phases and the mechanic kinds filter what is shown; the orientation follows the setting.
/// </summary>
public sealed partial class TeamsPage
{
    // The widths of the filter blocks that hold one control, in unscaled pixels.
    private const float PlanBlockWidth = 240f;
    private const float JobBlockWidth = 160f;

    // The timelines worked out for the sheet and filters shown, so the game data is read once per change and not
    // every frame.
    private MitCache? _mitCache;

    // The team the mit tab last showed, so a team picked (or reached from the overview) opens its remembered plan.
    private long _mitTeamId;

    private void DrawMit(ArFrame ar)
    {
        var team = CurrentTeam();
        if (team is null)
        {
            NoTeams(ar);
            return;
        }

        var plans = team.MitPlans ?? [];
        if (plans.Count == 0)
        {
            ar.EmptyState(T(LocKeys.TeamsTabMit), T(LocKeys.TeamsNoPlan), FontAwesomeIcon.ShieldAlt);
            return;
        }

        // Another team than last time: its plan as last chosen there (2.0 review), else the first.
        if (_mitTeamId != team.Id)
        {
            _mitTeamId = team.Id;
            var remembered = _config.TeamsMitPlan.GetValueOrDefault(team.Id.ToString(CultureInfo.InvariantCulture));
            _planIndex = Math.Max(0, plans.FindIndex(p => p.Id == remembered));
            _selectedJob = null;
        }

        if (_planIndex >= plans.Count)
        {
            _planIndex = 0;
        }

        // The website link of the page header opens this plan: the tab has no second one (2.0 review).
        var plan = plans[_planIndex];
        _activeQuery = $"?plan={plan.Id}";
        Ensure(_mitSlot, $"{team.Id}:{plan.Id}", ct => _teams.GetMitSheetAsync(team.Id, plan.Id, ct));
        var sheet = _mitSlot.Loading || _mitSlot.Error is not null ? null : _mitSlot.Value?.Data;
        var jobs = sheet?.Plan is null ? [] : PlanJobs(sheet);
        if (sheet?.Plan is not null)
        {
            _selectedJob ??= ResolveJob(plan.Id, jobs);
            SyncPhaseState($"{team.Id}:{plan.Id}", sheet);
        }

        // The filters side by side, wrapping on a narrow window. The runtime state seeds from the config defaults
        // on each plan change (see SyncPhaseState).
        using (ar.Flow())
        {
            DrawPlanFilter(ar, team.Id, plans);
            if (sheet?.Plan is not null)
            {
                DrawJobFilter(ar, plan, jobs);
                DrawPhaseChecks(ar, sheet);
                DrawTagFilter(ar);
            }
        }

        if (_mitSlot.Loading)
        {
            Loading(ar);
            return;
        }

        if (_mitSlot.Error is { } err)
        {
            Error(ar, err);
            return;
        }

        if (sheet?.Plan is null)
        {
            ar.Caption(T(LocKeys.TeamsNoPlan));
            return;
        }

        ar.Space();
        ar.Legend(MechanicLegend(ar));
        ar.Space(Spacing.Section);
        var activeJobs = _showAllJobs ? jobs : (string.IsNullOrEmpty(_selectedJob) ? [] : [_selectedJob]);
        DrawMitTimeline(ar, sheet, activeJobs);
    }

    /// <summary>The plan picker: a real name (name, then boss, then #id).</summary>
    private void DrawPlanFilter(ArFrame ar, long teamId, List<MitPlanRef> plans)
    {
        using var block = ar.FlowBlock(T(LocKeys.TeamsPlanLabel), PlanBlockWidth);
        var planRef = _planIndex;
        if (ar.Combo("##mitplan", ref planRef, [.. plans.Select(PlanLabel)]))
        {
            _planIndex = planRef;
            _selectedJob = null;
            _config.TeamsMitPlan[teamId.ToString(CultureInfo.InvariantCulture)] = plans[planRef].Id;
            _save();
        }
    }

    /// <summary>
    /// The job: every job, or one. One dropdown with "All jobs" as its first entry, so choosing all of them does not
    /// take a control away and move the filters after it (2.0 review).
    /// </summary>
    private void DrawJobFilter(ArFrame ar, MitPlanRef plan, string[] jobs)
    {
        if (jobs.Length == 0)
        {
            return;
        }

        using var block = ar.FlowBlock(T(LocKeys.TeamsJobLabel), JobBlockWidth);
        string[] items = [T(LocKeys.TeamsAllJobs), .. jobs];
        var index = _showAllJobs ? 0 : Math.Max(0, Array.IndexOf(jobs, _selectedJob)) + 1;
        if (!ar.Combo("##mitjob", ref index, items))
        {
            return;
        }

        _showAllJobs = index == 0;
        if (!_showAllJobs)
        {
            _selectedJob = jobs[index - 1];
            _config.TeamsPlanJob[plan.Id.ToString(CultureInfo.InvariantCulture)] = _selectedJob;
            _save();
        }

        SaveMitView();
    }

    private void DrawPhaseChecks(ArFrame ar, MitSheet sheet)
    {
        var phases = sheet.Plan?.Phases ?? [];
        if (_phaseChecked.Length <= 1)
        {
            return; // a single phase or none: nothing to filter
        }

        var names = Enumerable.Range(0, _phaseChecked.Length).Select(p => PhaseName(phases, p)).ToList();

        // The block takes the chips' width by itself (it remembers what it drew).
        using var block = ar.FlowBlock(T(LocKeys.TeamsPhasesLabel));
        for (var p = 0; p < _phaseChecked.Length; p++)
        {
            if (p > 0)
            {
                ImGui.SameLine();
            }

            var on = _phaseChecked[p];
            if (ar.Chip(names[p] + $"##phase{p}", ref on))
            {
                _phaseChecked[p] = on;
                SaveMitView();
            }
        }
    }

    private void DrawTagFilter(ArFrame ar)
    {
        string[] names = [T(LocKeys.TeamsTagRaidwide), T(LocKeys.TeamsTagTankbuster), T(LocKeys.TeamsTagOther)];
        using var block = ar.FlowBlock(T(LocKeys.TeamsFilterLabel));
        var changed = ar.Chip(names[0] + "##tRw", ref _tagRaidwide);
        ImGui.SameLine();
        changed |= ar.Chip(names[1] + "##tTb", ref _tagTankbuster);
        ImGui.SameLine();
        changed |= ar.Chip(names[2] + "##tOt", ref _tagOther);
        if (changed)
        {
            SaveMitView();
        }
    }

    /// <summary>The kinds of mechanic in the colours the timeline draws them in, as the filter chips name them.</summary>
    private LegendEntry[] MechanicLegend(ArFrame ar) =>
    [
        new(LegendSymbol.Swatch, T(LocKeys.TeamsTagRaidwide), ar.Style.Danger.Text),
        new(LegendSymbol.Swatch, T(LocKeys.TeamsTagTankbuster), ar.Style.Wait.Text),
        new(LegendSymbol.Swatch, T(LocKeys.TeamsTagOther), ar.Style.TextSecondary),
    ];

    private void DrawMitTimeline(ArFrame ar, MitSheet sheet, string[] jobs)
    {
        var signature = string.Join(
            '|',
            _localizer.Language,
            string.Join(',', jobs),
            string.Concat(_phaseChecked.Select(c => c ? '1' : '0')),
            _tagRaidwide,
            _tagTankbuster,
            _tagOther);
        if (_mitCache is not { } cache || !ReferenceEquals(cache.Sheet, sheet) || cache.Signature != signature)
        {
            cache = BuildTimeline(sheet, signature, jobs);
            _mitCache = cache;
        }

        if (cache.Mechanics.Count == 0 && cache.Lanes.All(l => l.Actions.Count == 0))
        {
            ar.Caption(T(LocKeys.TeamsNoPlacements));
            return;
        }

        // Every visible phase on one timeline, one after the other, its name on the library's phase boundary; the
        // times read from each phase's own start, as the server sends them. Left to right or top to bottom as the
        // settings say (operator decision 6). The lists are the cached ones: the library converts them once.
        ar.MitigationTimeline(
            "##mit",
            cache.Mechanics,
            cache.Lanes,
            cache.Duration,
            new MitTimelineOptions
            {
                Vertical = _config.TeamsMitVertical,
                Phases = cache.Phases,
                PhaseTimes = cache.Phases is not null,
                Height = VerticalTimelineHeight(ar),
            });
    }

    /// <summary>
    /// The vertical timeline's scrolling area down to the window's bottom (2.0 review): what is left below the
    /// cursor, less the library's fixed row of job names above it and the gap the tabs end with; never below the
    /// library's own 420, so a small window scrolls as before. In unscaled pixels, as the option takes it.
    /// </summary>
    private static float VerticalTimelineHeight(ArFrame ar)
    {
        var header = ImGui.GetTextLineHeight() + ar.Px(ar.Style.SpaceUnit * 3f);
        var below = ar.Px(ar.Style.Gap) + ImGui.GetStyle().ItemSpacing.Y;
        var left = (ImGui.GetContentRegionAvail().Y - header - below) / ar.Px(1f);
        return Math.Max(MitMinHeight, left);
    }

    private const float MitMinHeight = 420f;

    /// <summary>
    /// The timeline of the visible phases: their mechanics (filtered by kind), one lane per job with its planned
    /// actions, and the phases themselves. A phase shows when it is ticked and has anything left after the filters.
    /// </summary>
    /// <remarks>
    /// The server counts each phase from its own start (0:30 in phase three is not 0:30 in phase one). Each entry
    /// keeps that time and names its phase by its index among the visible ones; the library places the phases one
    /// after the other. A phase's length is its last mechanic or effect and ten seconds (at least thirty), so a
    /// mechanic's own duration counts too. A plan without phase names and with one phase has no phases at all: its
    /// times are the pull's. A use before the pull stays before the first phase's start.
    /// </remarks>
    private MitCache BuildTimeline(MitSheet sheet, string signature, string[] jobs)
    {
        var cooldowns = (sheet.Cooldowns ?? []).ToDictionary(c => c.Id, c => c);
        var rows = sheet.Rows ?? [];
        var placements = sheet.Placements ?? [];
        var phases = sheet.Plan?.Phases ?? [];
        var phaseCount = Math.Max(1, _phaseChecked.Length);
        var named = phaseCount > 1 || phases.Count > 0;
        var mechanics = new List<MitMechanic>();
        var actions = new Dictionary<string, List<MitAction>>(StringComparer.OrdinalIgnoreCase);
        foreach (var job in jobs)
        {
            actions.TryAdd(job, []);
        }

        var bands = new List<ArsenalUI.MitPhase>();
        var duration = 0;
        for (var p = 0; p < phaseCount; p++)
        {
            if (p < _phaseChecked.Length && !_phaseChecked[p])
            {
                continue;
            }

            var mechs = rows.Where(r => r.Phase == p && TagVisible(r.Tag)).OrderBy(r => r.TimeS).ToList();
            var places = placements.Where(pl => pl.Phase == p && pl.Job is not null && actions.ContainsKey(pl.Job)).OrderBy(pl => pl.TimeS).ToList();
            if (mechs.Count == 0 && places.Count == 0)
            {
                continue;
            }

            var index = bands.Count;
            mechanics.AddRange(mechs.Select(m => new MitMechanic(m.TimeS, m.Label ?? string.Empty, Heavy(m.Tag)) { Kind = KindOf(m.Tag), Phase = index }));
            foreach (var pl in places)
            {
                actions[pl.Job!].Add(MitUse(pl, cooldowns.GetValueOrDefault(pl.CatalogId)) with { Phase = index });
            }

            var end = mechs.Select(m => m.TimeS + Math.Max(0, m.DurationS))
                .Concat(places.Select(pl => pl.TimeS + Math.Max(0, cooldowns.GetValueOrDefault(pl.CatalogId)?.DurationS ?? 0)))
                .DefaultIfEmpty(0)
                .Max();
            var length = Math.Max(30, end + 10);
            bands.Add(new ArsenalUI.MitPhase(0f, PhaseName(phases, p)) { Length = length });

            // The last phase shown runs on until its last cooldown is back, so no cooldown bar is cut at the end.
            var recastEnd = places.Select(pl => pl.TimeS + (cooldowns.GetValueOrDefault(pl.CatalogId)?.RecastS ?? 0)).DefaultIfEmpty(0).Max();
            duration = Math.Max(length, recastEnd + 10);
        }

        var lanes = jobs.Select(job => new MitLane(job, JobId(job) is { } id ? 62100 + id : null, actions[job])).ToList();
        if (!named || bands.Count == 0)
        {
            return new MitCache(sheet, signature, mechanics, lanes, null, duration);
        }

        bands[^1] = bands[^1] with { Length = duration };
        return new MitCache(sheet, signature, mechanics, lanes, bands, 0f);
    }

    /// <summary>The kind of a mechanic from its tag, which gives its colour on the timeline.</summary>
    private static MechanicKind KindOf(string? tag) => MitTags.Of(tag) switch
    {
        MitTagKind.Raidwide => MechanicKind.Raidwide,
        MitTagKind.Tankbuster => MechanicKind.TankBuster,
        _ => MechanicKind.Other,
    };

    /// <summary>A raidwide or a tank buster is drawn as a heavy mechanic.</summary>
    private static bool Heavy(string? tag) => MitTags.Of(tag) != MitTagKind.Other;

    /// <summary>One planned use: its icon, effect and cooldown, and a hover written like the game's action tooltip.</summary>
    private MitAction MitUse(MitPlacement placement, MitCooldown? cd)
    {
        var name = cd is null
            ? $"#{placement.CatalogId}"
            : (German && !string.IsNullOrEmpty(cd.NameDe) ? cd.NameDe : cd.Name) ?? $"#{placement.CatalogId}";
        var iconId = cd is null ? 0u : ActionIcon(cd.ActionId);
        return new MitAction(
            placement.TimeS,
            iconId,
            ActionTooltip(cd, name),
            cd?.DurationS ?? 0,
            cd?.RecastS ?? 0);
    }

    /// <summary>
    /// The action's hover as lines: job and name, category, range and radius, cast and recast, and the description.
    /// The library's tooltip wraps it at a readable width.
    /// </summary>
    private string ActionTooltip(MitCooldown? cd, string name)
    {
        var text = new StringBuilder(cd is null ? name : $"{cd.Job}: {name}");
        if (cd is null)
        {
            return text.ToString();
        }

        try
        {
            var action = _data.GetExcelSheet<LuminaAction>()?.GetRowOrDefault(cd.ActionId);
            if (action is { } a)
            {
                var category = a.ActionCategory.ValueNullable?.Name.ExtractText();
                if (!string.IsNullOrEmpty(category))
                {
                    text.Append('\n').Append(category);
                }

                text.Append('\n').Append($"{T(LocKeys.TeamsRange)}: {(a.Range < 0 ? "-" : a.Range + "y")}   {T(LocKeys.TeamsRadius)}: {a.EffectRange}y");
                var cast = a.Cast100ms / 10.0;
                var recast = a.Recast100ms / 10.0;
                text.Append('\n').Append($"{T(LocKeys.TeamsCast)}: {(cast <= 0 ? T(LocKeys.TeamsInstant) : cast.ToString("0.#", CultureInfo.InvariantCulture) + "s")}   {T(LocKeys.TeamsRecast)}: {recast.ToString("0.#", CultureInfo.InvariantCulture)}s");

                // Evaluated, not only read: the values (a duration, a potency) sit in the game's macros, which
                // ExtractText drops ("Dauer:  Sekunden").
                var desc = _data.GetExcelSheet<Lumina.Excel.Sheets.ActionTransient>()?.GetRowOrDefault(cd.ActionId) is { } transient
                    ? _seStrings.Evaluate(transient.Description).ExtractText()
                    : null;
                if (!string.IsNullOrEmpty(desc))
                {
                    text.Append("\n\n").Append(desc.Replace("\r", string.Empty, StringComparison.Ordinal));
                }
            }
        }
        catch
        {
            // Fall back to just the name if the game data can't be read.
        }

        return text.ToString();
    }

    // --- Mit helpers ------------------------------------------------------------------------------

    private static string PlanLabel(MitPlanRef plan) =>
        !string.IsNullOrWhiteSpace(plan.Name) ? plan.Name! : !string.IsNullOrWhiteSpace(plan.Boss) ? plan.Boss! : $"#{plan.Id}";

    private static string[] PlanJobs(MitSheet sheet)
    {
        var jobs = (sheet.Plan?.Jobs ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToArray();
        if (jobs.Length == 0 && sheet.Placements is { } pls)
        {
            jobs = pls.Where(p => p.Job is not null).Select(p => p.Job!).Distinct().ToArray();
        }

        return jobs;
    }

    private void SyncPhaseState(string planKey, MitSheet sheet)
    {
        var maxPhase = 0;
        foreach (var r in sheet.Rows ?? [])
        {
            maxPhase = Math.Max(maxPhase, r.Phase);
        }

        foreach (var p in sheet.Placements ?? [])
        {
            maxPhase = Math.Max(maxPhase, p.Phase);
        }

        var count = maxPhase + 1;
        if (planKey != _mitPlanKey || _phaseChecked.Length != count)
        {
            // A new plan: the view as it was left there (2.0 review), else the configured defaults.
            var remembered = _config.TeamsMitView.GetValueOrDefault(planKey);
            if (planKey != _mitPlanKey)
            {
                _showAllJobs = remembered?.AllJobs ?? _config.TeamsDefaultAllJobs;
                _tagRaidwide = remembered?.Raidwide ?? true;
                _tagTankbuster = remembered?.Tankbuster ?? true;
                _tagOther = remembered?.Other ?? _config.TeamsDefaultShowOther;
            }

            _mitPlanKey = planKey;
            if (remembered?.Phases is { } ticks && ticks.Length == count && ticks.Contains('1', StringComparison.Ordinal))
            {
                _phaseChecked = [.. ticks.Select(c => c == '1')];
            }
            else
            {
                var allPhases = _config.TeamsDefaultAllPhases || count <= 1;
                _phaseChecked = Enumerable.Range(0, count).Select(i => allPhases || i == 0).ToArray();
            }
        }
    }

    /// <summary>Remembers the plan's view (all jobs, phases, kinds of mechanic) for the next time it opens.</summary>
    private void SaveMitView()
    {
        if (string.IsNullOrEmpty(_mitPlanKey))
        {
            return;
        }

        _config.TeamsMitView[_mitPlanKey] = new MitViewState
        {
            AllJobs = _showAllJobs,
            Phases = string.Concat(_phaseChecked.Select(c => c ? '1' : '0')),
            Raidwide = _tagRaidwide,
            Tankbuster = _tagTankbuster,
            Other = _tagOther,
        };
        _save();
    }

    private static string PhaseName(List<PhaseName> phases, int index)
    {
        if (index >= 0 && index < phases.Count)
        {
            var phase = phases[index];
            if (!string.IsNullOrEmpty(phase.De) || !string.IsNullOrEmpty(phase.En))
            {
                return phase.De ?? phase.En!;
            }
        }

        return $"P{index + 1}";
    }

    private bool TagVisible(string? tag) => MitTags.Of(tag) switch
    {
        MitTagKind.Raidwide => _tagRaidwide,
        MitTagKind.Tankbuster => _tagTankbuster,
        _ => _tagOther,
    };

    private string ResolveJob(long planId, string[] jobs)
    {
        if (jobs.Length == 0)
        {
            return string.Empty;
        }

        var current = CurrentJob();
        if (current is not null && jobs.Contains(current, StringComparer.OrdinalIgnoreCase))
        {
            return jobs.First(j => j.Equals(current, StringComparison.OrdinalIgnoreCase));
        }

        if (_config.TeamsPlanJob.TryGetValue(planId.ToString(), out var remembered) && jobs.Contains(remembered))
        {
            return remembered;
        }

        return jobs[0];
    }

    private uint ActionIcon(uint actionId)
    {
        if (actionId == 0)
        {
            return 0;
        }

        try
        {
            var sheet = _data.GetExcelSheet<LuminaAction>();
            return sheet?.GetRowOrDefault(actionId)?.Icon ?? 0u;
        }
        catch
        {
            return 0;
        }
    }

    private string? CurrentJob()
    {
        try
        {
            return _playerState.IsLoaded ? _playerState.ClassJob.ValueNullable?.Abbreviation.ExtractText()?.ToUpperInvariant() : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// The timeline of one sheet under one set of filters, ready to draw and kept between frames (the library
    /// converts the phase times once per list): the mechanics, a lane per job, the visible phases (null for a plan
    /// without phases) and, without phases, the timeline's length.
    /// </summary>
    private sealed record MitCache(
        MitSheet Sheet,
        string Signature,
        IReadOnlyList<MitMechanic> Mechanics,
        IReadOnlyList<MitLane> Lanes,
        IReadOnlyList<ArsenalUI.MitPhase>? Phases,
        float Duration);
}
