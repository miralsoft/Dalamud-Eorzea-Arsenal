using System.Globalization;
using System.Text;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Utility;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using LuminaAction = Lumina.Excel.Sheets.Action;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The mit cheat sheet: per plan its mechanics and each job's planned cooldowns on a time axis, one timeline per
/// phase. Job, phases and the mechanic tags filter what is shown.
/// </summary>
public sealed partial class TeamsPage
{
    // Wider than this and the action's description wraps in its hover.
    private const float TooltipWidth = 340f;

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

        // Plan picker: a real name (name, then boss, then #id).
        var planNames = plans.Select(PlanLabel).ToArray();
        var planRef = _planIndex;
        if (Combo(ar, ar.Px(240f), T(LocKeys.TeamsPlanLabel), ref planRef, planNames))
        {
            _planIndex = planRef;
            _selectedJob = null;
        }

        var plan = plans[_planIndex];
        _activeQuery = $"?plan={plan.Id}";
        ImGui.SameLine();
        if (ar.Button(T(LocKeys.TeamsOpenWeb), ButtonKind.Text))
        {
            OpenApp($"/teams/{team.Id}/mit?plan={plan.Id}");
        }

        Ensure(_mitSlot, $"{team.Id}:{plan.Id}", ct => _teams.GetMitSheetAsync(team.Id, plan.Id, ct));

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

        var sheet = _mitSlot.Value?.Data;
        if (sheet?.Plan is null)
        {
            ar.Caption(T(LocKeys.TeamsNoPlan));
            return;
        }

        var jobs = PlanJobs(sheet);
        _selectedJob ??= ResolveJob(plan.Id, jobs);
        SyncPhaseState($"{team.Id}:{plan.Id}", sheet);

        // Controls: job, phases, tag filter. The runtime state seeds from the config defaults on each plan
        // change (see SyncPhaseState).
        ar.Checkbox(T(LocKeys.TeamsAllJobs), ref _showAllJobs);
        var showAll = _showAllJobs;

        if (!showAll && jobs.Length > 0)
        {
            var jobIdx = Math.Max(0, Array.IndexOf(jobs, _selectedJob));
            var jobRef = jobIdx;
            if (Combo(ar, ar.Px(140f), T(LocKeys.TeamsJobLabel), ref jobRef, jobs))
            {
                _selectedJob = jobs[jobRef];
                _config.TeamsPlanJob[plan.Id.ToString()] = _selectedJob;
                _save();
            }
        }

        DrawPhaseChecks(ar, sheet);
        DrawTagFilter(ar);
        ar.Divider();

        var activeJobs = showAll ? jobs : (string.IsNullOrEmpty(_selectedJob) ? [] : [_selectedJob]);
        DrawMitTimeline(ar, sheet, activeJobs);
    }

    private void DrawPhaseChecks(ArFrame ar, MitSheet sheet)
    {
        var phases = sheet.Plan?.Phases ?? [];
        if (_phaseChecked.Length <= 1)
        {
            return; // a single phase or none: nothing to filter
        }

        ImGui.AlignTextToFramePadding();
        ar.Caption(T(LocKeys.TeamsPhasesLabel));
        for (var p = 0; p < _phaseChecked.Length; p++)
        {
            ImGui.SameLine();
            var on = _phaseChecked[p];
            if (ar.Chip(PhaseName(phases, p) + $"##phase{p}", ref on))
            {
                _phaseChecked[p] = on;
            }
        }
    }

    private void DrawTagFilter(ArFrame ar)
    {
        ImGui.AlignTextToFramePadding();
        ar.Caption(T(LocKeys.TeamsFilterLabel));
        ImGui.SameLine();
        ar.Chip(T(LocKeys.TeamsTagRaidwide) + "##tRw", ref _tagRaidwide);
        ImGui.SameLine();
        ar.Chip(T(LocKeys.TeamsTagTankbuster) + "##tTb", ref _tagTankbuster);
        ImGui.SameLine();
        ar.Chip(T(LocKeys.TeamsTagOther) + "##tOt", ref _tagOther);
    }

    private void DrawMitTimeline(ArFrame ar, MitSheet sheet, string[] jobs)
    {
        var signature = string.Join(
            '|',
            _localizer.Language,
            string.Join(',', jobs),
            string.Concat(_phaseChecked.Select(c => c ? '1' : '0')),
            _tagRaidwide,
            _tagTankbuster,
            _tagOther,
            ar.Px(TooltipWidth).ToString(CultureInfo.InvariantCulture));
        if (_mitCache is not { } cache || !ReferenceEquals(cache.Sheet, sheet) || cache.Signature != signature)
        {
            cache = new MitCache(sheet, signature, BuildPhases(sheet, jobs, ar.Px(TooltipWidth)));
            _mitCache = cache;
        }

        if (cache.Phases.Count == 0)
        {
            ar.Caption(T(LocKeys.TeamsNoPlacements));
            return;
        }

        // One timeline per phase; each scrolls along its time axis by itself, and the page scrolls down.
        var showPhaseHeaders = Math.Max(1, _phaseChecked.Length) > 1;
        foreach (var phase in cache.Phases)
        {
            if (showPhaseHeaders)
            {
                ar.Divider(phase.Name);
            }

            ar.MitigationTimeline($"##mit{phase.Index}", phase.Mechanics, phase.Lanes, phase.Duration);
        }
    }

    /// <summary>
    /// The visible phases with their mechanics (filtered by tag) and one lane per job with its planned actions. A
    /// phase shows when it is ticked and has anything left after the filters.
    /// </summary>
    private List<MitPhase> BuildPhases(MitSheet sheet, string[] jobs, float wrapWidth)
    {
        var cooldowns = (sheet.Cooldowns ?? []).ToDictionary(c => c.Id, c => c);
        var rows = sheet.Rows ?? [];
        var placements = sheet.Placements ?? [];
        var phases = sheet.Plan?.Phases ?? [];
        var phaseCount = Math.Max(1, _phaseChecked.Length);
        var visible = new List<MitPhase>();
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

            // The axis starts at the pull; a planned use before it (a pre-pull shield) sits at the start and its
            // hover names the real time.
            var mechanics = mechs
                .Select(m => new MitMechanic(Math.Max(0, m.TimeS), MechanicLabel(m), Heavy(m.Tag)))
                .ToList();
            var lanes = jobs
                .Select(job => new MitLane(
                    job,
                    JobId(job) is { } id ? 62100 + id : null,
                    places
                        .Where(pl => string.Equals(pl.Job, job, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(pl => pl.TimeS)
                        .Select(pl => MitUse(pl, cooldowns.GetValueOrDefault(pl.CatalogId), wrapWidth))
                        .ToList()))
                .ToList();

            var end = mechs.Select(m => m.TimeS + Math.Max(0, m.DurationS))
                .Concat(places.Select(pl => pl.TimeS + Math.Max(cooldowns.GetValueOrDefault(pl.CatalogId)?.DurationS ?? 0, cooldowns.GetValueOrDefault(pl.CatalogId)?.RecastS ?? 0)))
                .DefaultIfEmpty(0)
                .Max();
            visible.Add(new MitPhase(p, PhaseName(phases, p), mechanics, lanes, Math.Max(30, end + 10)));
        }

        return visible;
    }

    /// <summary>
    /// A mechanic's name and its kind in the player's words ("Mana Burst · Raidwide"), as the filter chips name
    /// it; an unknown kind as the server sent it. Not in English brackets ("[raidwide]", 2.0 review).
    /// </summary>
    private string MechanicLabel(MitRow m)
    {
        if (string.IsNullOrEmpty(m.Tag))
        {
            return m.Label ?? string.Empty;
        }

        var t = m.Tag.ToLowerInvariant();
        var kind = t.Contains("raid") ? T(LocKeys.TeamsTagRaidwide) : t.Contains("tank") ? T(LocKeys.TeamsTagTankbuster) : m.Tag;
        return $"{m.Label} · {kind}";
    }

    /// <summary>A raidwide or a tank buster is drawn as a heavy mechanic.</summary>
    private static bool Heavy(string? tag)
    {
        var t = tag?.ToLowerInvariant() ?? string.Empty;
        return t.Contains("raid") || t.Contains("tank");
    }

    /// <summary>One planned use: its icon, effect and cooldown, and a hover written like the game's action tooltip.</summary>
    private MitAction MitUse(MitPlacement placement, MitCooldown? cd, float wrapWidth)
    {
        var name = cd is null
            ? $"#{placement.CatalogId}"
            : (German && !string.IsNullOrEmpty(cd.NameDe) ? cd.NameDe : cd.Name) ?? $"#{placement.CatalogId}";
        var iconId = cd is null ? 0u : ActionIcon(cd.ActionId);
        return new MitAction(
            Math.Max(0, placement.TimeS),
            iconId,
            ActionTooltip(cd, name, placement.TimeS, wrapWidth),
            cd?.DurationS ?? 0,
            cd?.RecastS ?? 0);
    }

    /// <summary>
    /// The action's hover as lines: job and name, category, range and radius, cast and recast, and the description
    /// wrapped to a readable width. A use before the pull also names its time, which the axis cannot show.
    /// </summary>
    private string ActionTooltip(MitCooldown? cd, string name, int timeS, float wrapWidth)
    {
        var text = new StringBuilder(cd is null ? name : $"{cd.Job}: {name}");
        if (timeS < 0)
        {
            text.Append("  (").Append(FormatTime(timeS)).Append(')');
        }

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
                    text.Append("\n\n").Append(Wrap(desc, wrapWidth));
                }
            }
        }
        catch
        {
            // Fall back to just the name if the game data can't be read.
        }

        return text.ToString();
    }

    /// <summary>Breaks a text into lines no wider than <paramref name="width"/> at spaces, keeping its own line breaks.</summary>
    private static string Wrap(string text, float width)
    {
        var result = new StringBuilder(text.Length + 16);
        foreach (var paragraph in text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            if (result.Length > 0)
            {
                result.Append('\n');
            }

            var line = new StringBuilder();
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = line.Length == 0 ? word : $"{line} {word}";
                if (line.Length > 0 && ImGui.CalcTextSize(candidate).X > width)
                {
                    result.Append(line).Append('\n');
                    line.Clear().Append(word);
                }
                else
                {
                    line.Clear().Append(candidate);
                }
            }

            result.Append(line);
        }

        return result.ToString();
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

    private bool TagVisible(string? tag)
    {
        var t = tag?.ToLowerInvariant() ?? string.Empty;
        if (t.Contains("raid"))
        {
            return _tagRaidwide;
        }

        return t.Contains("tank") ? _tagTankbuster : _tagOther;
    }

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

    private static string FormatTime(int seconds)
    {
        var sign = seconds < 0 ? "-" : string.Empty;
        var s = Math.Abs(seconds);
        return $"{sign}{s / 60}:{s % 60:00}";
    }

    /// <summary>One phase's timeline, ready to draw.</summary>
    private sealed record MitPhase(int Index, string Name, IReadOnlyList<MitMechanic> Mechanics, IReadOnlyList<MitLane> Lanes, float Duration);

    /// <summary>The timelines of one sheet under one set of filters.</summary>
    private sealed record MitCache(MitSheet Sheet, string Signature, IReadOnlyList<MitPhase> Phases);
}
