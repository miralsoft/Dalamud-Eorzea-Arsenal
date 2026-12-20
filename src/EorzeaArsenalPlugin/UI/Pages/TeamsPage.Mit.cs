using System.Globalization;
using System.Text;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Utility;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using LuminaAction = Lumina.Excel.Sheets.Action;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The mit cheat sheet: per plan its mechanics and each job's planned cooldowns on a time axis, one timeline per
/// phase (each phase counts from its own start, as the server's times do), its name on the timeline's band. Job,
/// phases and the mechanic kinds filter what is shown; the orientation follows the setting.
/// </summary>
public sealed partial class TeamsPage
{
    // The widths of the filter blocks that hold one control, in unscaled pixels.
    private const float PlanBlockWidth = 240f;
    private const float JobBlockWidth = 160f;

    // The timelines worked out for the sheet and filters shown, so the game data is read once per change and not
    // every frame.
    private MitCache? _mitCache;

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
            DrawPlanFilter(ar, plans);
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
    private void DrawPlanFilter(ArFrame ar, List<MitPlanRef> plans)
    {
        using var block = ar.FlowBlock(T(LocKeys.TeamsPlanLabel), PlanBlockWidth);
        var planRef = _planIndex;
        if (ar.Combo("##mitplan", ref planRef, [.. plans.Select(PlanLabel)]))
        {
            _planIndex = planRef;
            _selectedJob = null;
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
    }

    private void DrawPhaseChecks(ArFrame ar, MitSheet sheet)
    {
        var phases = sheet.Plan?.Phases ?? [];
        if (_phaseChecked.Length <= 1)
        {
            return; // a single phase or none: nothing to filter
        }

        var names = Enumerable.Range(0, _phaseChecked.Length).Select(p => PhaseName(phases, p)).ToList();
        using var block = ar.FlowBlock(T(LocKeys.TeamsPhasesLabel), ChipsWidth(ar, names));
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
            }
        }
    }

    private void DrawTagFilter(ArFrame ar)
    {
        string[] names = [T(LocKeys.TeamsTagRaidwide), T(LocKeys.TeamsTagTankbuster), T(LocKeys.TeamsTagOther)];
        using var block = ar.FlowBlock(T(LocKeys.TeamsFilterLabel), ChipsWidth(ar, names));
        ar.Chip(names[0] + "##tRw", ref _tagRaidwide);
        ImGui.SameLine();
        ar.Chip(names[1] + "##tTb", ref _tagTankbuster);
        ImGui.SameLine();
        ar.Chip(names[2] + "##tOt", ref _tagOther);
    }

    /// <summary>
    /// How wide a row of chips is when every one is ticked (a ticked chip carries a tick before its text), in
    /// unscaled pixels for a flow block: the library's chip measures, padding on both sides and the tick.
    /// </summary>
    private static float ChipsWidth(ArFrame ar, IReadOnlyList<string> labels)
    {
        var unit = ar.Px(ar.Style.SpaceUnit);
        var mark = ImGui.GetTextLineHeight() * 0.8f;
        var width = ImGui.GetStyle().ItemSpacing.X * Math.Max(0, labels.Count - 1);
        foreach (var label in labels)
        {
            width += (unit * 7f) + mark + ImGui.CalcTextSize(label).X;
        }

        return width / ar.Px(1f);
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
            cache = new MitCache(sheet, signature, BuildPhases(sheet, jobs));
            _mitCache = cache;
        }

        if (cache.Phases.Count == 0)
        {
            ar.Caption(T(LocKeys.TeamsNoPlacements));
            return;
        }

        // One timeline per phase, its name on its band; each scrolls along its time axis by itself, and the page
        // scrolls down. Left to right or top to bottom as the settings say (operator decision 6).
        var first = true;
        foreach (var phase in cache.Phases)
        {
            if (!first)
            {
                ar.Space(Spacing.Section);
            }

            first = false;
            ar.MitigationTimeline(
                $"##mit{phase.Index}",
                phase.Mechanics,
                phase.Lanes,
                phase.Duration,
                new MitTimelineOptions { Vertical = _config.TeamsMitVertical, Phases = phase.Bands });
        }
    }

    /// <summary>
    /// The visible phases with their mechanics (filtered by kind) and one lane per job with its planned actions. A
    /// phase shows when it is ticked and has anything left after the filters.
    /// </summary>
    /// <remarks>
    /// The server counts each phase from its own start (0:30 in phase three is not 0:30 in phase one), so every
    /// phase is a timeline of its own from 0. Its band names it; a use before the pull, which only the first phase
    /// can have, gets a band of its own before it.
    /// </remarks>
    private List<MitPhaseView> BuildPhases(MitSheet sheet, string[] jobs)
    {
        var cooldowns = (sheet.Cooldowns ?? []).ToDictionary(c => c.Id, c => c);
        var rows = sheet.Rows ?? [];
        var placements = sheet.Placements ?? [];
        var phases = sheet.Plan?.Phases ?? [];
        var phaseCount = Math.Max(1, _phaseChecked.Length);
        var named = phaseCount > 1 || phases.Count > 0;
        var visible = new List<MitPhaseView>();
        for (var p = 0; p < phaseCount; p++)
        {
            if (p < _phaseChecked.Length && !_phaseChecked[p])
            {
                continue;
            }

            var mechs = rows.Where(r => r.Phase == p && TagVisible(r.Tag)).OrderBy(r => r.TimeS).ToList();
            var places = placements.Where(pl => pl.Phase == p && jobs.Contains(pl.Job, StringComparer.OrdinalIgnoreCase)).ToList();
            if (mechs.Count == 0 && places.Count == 0)
            {
                continue;
            }

            var mechanics = mechs
                .Select(m => new MitMechanic(m.TimeS, m.Label ?? string.Empty, Heavy(m.Tag)) { Kind = KindOf(m.Tag) })
                .ToList();
            var lanes = jobs
                .Select(job => new MitLane(
                    job,
                    JobId(job) is { } id ? 62100 + id : null,
                    places
                        .Where(pl => string.Equals(pl.Job, job, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(pl => pl.TimeS)
                        .Select(pl => MitUse(pl, cooldowns.GetValueOrDefault(pl.CatalogId)))
                        .ToList()))
                .ToList();

            var end = mechs.Select(m => m.TimeS + Math.Max(0, m.DurationS))
                .Concat(places.Select(pl => pl.TimeS + Math.Max(cooldowns.GetValueOrDefault(pl.CatalogId)?.DurationS ?? 0, cooldowns.GetValueOrDefault(pl.CatalogId)?.RecastS ?? 0)))
                .DefaultIfEmpty(0)
                .Max();
            var earliest = mechs.Select(m => m.TimeS).Concat(places.Select(pl => pl.TimeS)).DefaultIfEmpty(0).Min();
            visible.Add(new MitPhaseView(p, mechanics, lanes, Math.Max(30, end + 10), Bands(PhaseName(phases, p), earliest, named)));
        }

        return visible;
    }

    /// <summary>
    /// The bands of one phase's timeline: "Pre-pull" from its earliest use where one lies before the pull, then the
    /// phase's name from 0. Nothing for a plan without phases and without a use before the pull.
    /// </summary>
    private List<ArsenalUI.MitPhase>? Bands(string name, int earliest, bool named)
    {
        var bands = new List<ArsenalUI.MitPhase>(2);
        if (earliest < 0)
        {
            bands.Add(new ArsenalUI.MitPhase(earliest, T(LocKeys.TeamsMitPrePull)));
        }

        if (named || bands.Count > 0)
        {
            bands.Add(new ArsenalUI.MitPhase(0f, name));
        }

        return bands.Count > 0 ? bands : null;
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

                var desc = _data.GetExcelSheet<Lumina.Excel.Sheets.ActionTransient>()?.GetRowOrDefault(cd.ActionId)?.Description.ExtractText();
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
            if (planKey != _mitPlanKey)
            {
                // A new plan: seed the filters from the configured defaults.
                _showAllJobs = _config.TeamsDefaultAllJobs;
                _tagRaidwide = true;
                _tagTankbuster = true;
                _tagOther = _config.TeamsDefaultShowOther;
            }

            _mitPlanKey = planKey;
            var allPhases = _config.TeamsDefaultAllPhases || count <= 1;
            _phaseChecked = Enumerable.Range(0, count).Select(i => allPhases || i == 0).ToArray();
        }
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

    /// <summary>One phase's timeline, ready to draw: its mechanics, a lane per job, its length and its bands.</summary>
    private sealed record MitPhaseView(int Index, IReadOnlyList<MitMechanic> Mechanics, IReadOnlyList<MitLane> Lanes, float Duration, IReadOnlyList<ArsenalUI.MitPhase>? Bands);

    /// <summary>The timelines of one sheet under one set of filters.</summary>
    private sealed record MitCache(MitSheet Sheet, string Signature, IReadOnlyList<MitPhaseView> Phases);
}
