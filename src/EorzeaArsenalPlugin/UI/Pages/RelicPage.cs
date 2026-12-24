using System.Globalization;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;
using EorzeaArsenal.Plugin.Gear;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The relic page (server 1.5), laid out like the website's relic page: per series a section with "x of y
/// jobs done" and a progress bar on one row, per open job its icon and name, its stages as a track (held, ticked by hand,
/// missing) and the next stage by name, which opens the job's row on the website; the finished jobs fold under
/// one line. Combat and crafting/gathering are two tabs (the folded line replaced the old "only open" filter). Everything shown comes
/// from the server through <see cref="RelicService"/>; a stage is ticked only when the player clicks it.
/// </summary>
public sealed class RelicPage : IMainPage, IDisposable
{
    /// <summary>The library's own stage size: at the smaller 24 the numbers 10 to 20 were cramped in their circles.</summary>
    private const float StageSize = 26f;

    private readonly Localizer _localizer;
    private readonly RelicService _relics;
    private readonly Func<long?> _characterId;
    private readonly Func<bool> _inventorySyncOn;
    private readonly Func<string> _webAppBase;
    private readonly Action<string> _openLink;
    private readonly Action _openConfig;
    private readonly ILog _log;
    private readonly Func<int, string> _gameItemName;
    private readonly Func<string, GameJob?> _job;
    private readonly CancellationTokenSource _cts = new();
    private volatile string? _message;
    private volatile bool _ticking;
    private readonly ScrolledNotice _said = new();

    /// <summary>The tab: 0 combat, 1 crafting and gathering.</summary>
    private int _tab;

    /// <summary>Creates the page.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="relics">The relic service.</param>
    /// <param name="characterId">The logged-in character's server id, or <see langword="null"/> when not known yet.</param>
    /// <param name="inventorySyncOn">Whether the inventory sync is switched on.</param>
    /// <param name="webAppBase">The website's base address, for the links.</param>
    /// <param name="openLink">Opens an http(s) address in the browser.</param>
    /// <param name="openConfig">Opens the settings.</param>
    /// <param name="log">Diagnostics sink.</param>
    /// <param name="gameItemName">The game's name of an item, for a piece the server sends without one.</param>
    /// <param name="job">The game's row for a job code, or <see langword="null"/>.</param>
    public RelicPage(
        Localizer localizer,
        RelicService relics,
        Func<long?> characterId,
        Func<bool> inventorySyncOn,
        Func<string> webAppBase,
        Action<string> openLink,
        Action openConfig,
        ILog log,
        Func<int, string> gameItemName,
        Func<string, GameJob?> job)
    {
        _localizer = localizer;
        _relics = relics;
        _characterId = characterId;
        _inventorySyncOn = inventorySyncOn;
        _webAppBase = webAppBase;
        _openLink = openLink;
        _openConfig = openConfig;
        _log = log;
        _gameItemName = gameItemName;
        _job = job;
    }

    private string T(string key) => _localizer.Get(key);

    private bool German => _localizer.Language == Localizer.German;

    private string Language => German ? Localizer.German : Localizer.English;

    /// <summary>Shows a short message at the bottom of the main window.</summary>
    internal Action<string, ToastKind>? Toast { get; set; }

    /// <inheritdoc />
    public void OnShow()
    {
        // Opening the view is one of the moments the contract names for reading the progress.
        _relics.Invalidate();
        _message = null;
    }

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        var characterId = _characterId();
        if (_relics.NeedsRead(Language, characterId) && !_relics.Loading)
        {
            var language = Language;
            _ = Task.Run(() => _relics.RefreshAsync(language, characterId, _cts.Token));
        }

        var mine = _relics.Mine;
        if (!_inventorySyncOn() || mine is { InventorySynced: false })
        {
            // No title: "Relics" above a notice on the relic page said nothing the page does not.
            ar.Callout(T(LocKeys.RelicInventoryOff), CalloutKind.Warning);
            if (ar.Button(T(LocKeys.OpenSettings), ButtonKind.Tonal))
            {
                _openConfig();
            }
        }

        _said.Show(_message, ToastKind.Warning, Toast);
        if (_message is { } message)
        {
            ar.Callout(message, CalloutKind.Warning);
        }

        var catalog = _relics.CatalogFor(Language);
        if (catalog is null)
        {
            if (_relics.LastError is { } error && !_relics.Loading)
            {
                ar.Callout(T(LocKeys.RelicError), error.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? error.Kind.ToString(), CalloutKind.Error);
            }
            else
            {
                ar.Caption(T(LocKeys.RelicLoading));
                ar.Skeleton(4);
            }

            return;
        }

        if (mine is null && !_relics.Loading && _relics.LastError is null)
        {
            ar.Caption(T(LocKeys.RelicNoCharacter));
        }

        // The section step between a notice above and the tabs, where there is one; nothing at the very top.
        if (ImGui.GetCursorPosY() > ImGui.GetCursorStartPos().Y)
        {
            ar.Space(Spacing.Section);
        }

        ar.Tabs("##relicTabs", ref _tab, [T(LocKeys.RelicCombat), T(LocKeys.RelicCraft)]);

        DrawLegend(ar);

        var kind = _tab == 0 ? "combat" : "craft";
        var groups = RelicService.NewestFirst(catalog.Series.Where(s => string.Equals(s.Kind, kind, StringComparison.Ordinal))).ToList();

        // One label column for every group of the tab, as wide as its widest "21 of 21 jobs done", so the bars
        // start in one place and do not shift as a count grows.
        var labelWidth = 0f;
        foreach (var series in groups)
        {
            if (mine?.Series.FirstOrDefault(s => s.Key == series.Key) is { } p)
            {
                labelWidth = MathF.Max(labelWidth, ImGui.CalcTextSize(SeriesCount(p.Of, p.Of)).X);
                labelWidth = MathF.Max(labelWidth, ImGui.CalcTextSize(SeriesCount(p.Done, p.Of)).X);
            }
        }

        foreach (var series in groups)
        {
            var progress = mine?.Series.FirstOrDefault(s => s.Key == series.Key);

            // The section shows its title as given, so the identity goes on the ID stack, not into the title.
            // Every group starts folded: the folded header with its bar is the summary (operator decision).
            // The section keeps the section step before itself, so no gap is added between groups.
            ImGui.PushID(series.Key);
            var open = ar.Section(series.Name ?? series.Key, defaultOpen: false);
            ImGui.PopID();
            if (progress is not null)
            {
                DrawSeriesProgress(ar, progress, labelWidth);
            }

            if (open)
            {
                ar.Space();
                DrawSeries(ar, series, progress, characterId);
            }
        }
    }

    /// <summary>"4 of 21 jobs done" or its one-job form.</summary>
    private string SeriesCount(int done, int of) =>
        _localizer.Get(of == 1 ? LocKeys.RelicSeriesCountOne : LocKeys.RelicSeriesCountMany, done, of);

    /// <summary>
    /// A group's progress on one row: "4 of 21 jobs done" in the body size, then the bar with the percent beside
    /// it, the bar's value column reserved for "100 %" so it does not jump (operator decision: save the row).
    /// </summary>
    private void DrawSeriesProgress(ArFrame ar, MyRelicSeries progress, float labelWidth)
    {
        var left = ImGui.GetCursorPosX();
        ar.RowText(SeriesCount(progress.Done, progress.Of));
        ImGui.SameLine(left + labelWidth + ImGui.GetStyle().ItemSpacing.X);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        ar.ProgressBar(progress.Of > 0 ? Math.Clamp(progress.Done / (float)progress.Of, 0f, 1f) : 0f);
    }

    /// <summary>
    /// The three stage marks with their names in the library's legend (a quiet frame that never reacts to the
    /// pointer), and a "?" with what counts and what a click does: long text goes behind the "?".
    /// </summary>
    private void DrawLegend(ArFrame ar)
    {
        ar.Legend(
        [
            LegendEntry.FromStage(StageState.Held, T(LocKeys.RelicLegendHeld)),
            LegendEntry.FromStage(StageState.Ticked, T(LocKeys.RelicLegendTicked)),
            LegendEntry.FromStage(StageState.Missing, T(LocKeys.RelicLegendMissing)),
        ]);
        ImGui.SameLine();
        ar.HelpMarker($"{T(LocKeys.RelicLegendHint)}\n\n{T(LocKeys.RelicReminder)}");
    }

    /// <summary>
    /// A group's jobs: the open ones as rows, the finished ones folded under one line ("17 jobs done"), so a
    /// group with many finished jobs does not push its two open ones out of view.
    /// The fold is the filter: the operator dropped "all / only open" as one click too many (2.0 review).
    /// </summary>
    private void DrawSeries(ArFrame ar, RelicSeries series, MyRelicSeries? progress, long? characterId)
    {
        var rows = RelicService.Rows(series, progress).ToList();
        if (rows.Count == 0)
        {
            return;
        }

        // One stage column width for both parts, so the tracks line up when the finished ones are unfolded.
        var mostStages = rows.Max(r => r.Stages.Count);
        DrawRows(ar, series, [.. rows.Where(r => !r.Done)], mostStages, characterId);

        var finished = rows.Where(r => r.Done).ToList();
        if (finished.Count == 0)
        {
            return;
        }

        // A fixed label keeps the fold state when the count changes; the count is the node's own number.
        ImGui.PushID($"{series.Key}.finished");
        if (ar.TreeNode(T(LocKeys.RelicFinished), FontAwesomeIcon.CheckCircle, finished.Count))
        {
            DrawRows(ar, series, finished, mostStages, characterId);
            ar.TreePop();
        }

        ImGui.PopID();
    }

    /// <summary>Job rows in three columns by position: the job, the stages, what comes next.</summary>
    private void DrawRows(ArFrame ar, RelicSeries series, List<RelicJobRow> rows, int mostStages, long? characterId)
    {
        var left = ImGui.GetCursorPosX();
        var jobWidth = ar.Px(200f);
        // The track's own step per stage (circle and gap), so the column after it starts one gap behind the last
        // stage of the longest track; where that leaves no room, "next" goes under the stages.
        var stagesWidth = ar.Px((StageSize + (ar.Style.SpaceUnit * 3f)) * mostStages);

        // One place for "next" in the whole series (2.0 review, round 4): beside the tracks when the widest of them fits
        // there, else under the stages on every row, so the rows do not alternate.
        var column = left + jobWidth + stagesWidth;
        var right = left + ImGui.GetContentRegionAvail().X;
        var widest = rows.Where(r => !r.Done && r.Next is not null).Select(r => NextWidth(ar, r.Next!)).DefaultIfEmpty(0f).Max();
        var beside = right - column >= widest;
        foreach (var row in rows)
        {
            ImGui.PushID($"{series.Key}.{row.Job}");
            DrawJob(ar, row.Job);

            ImGui.SameLine(left + jobWidth);
            var names = row.Stages.Select((s, i) => StageTip(row, s, i + 1)).ToList();
            // Kept to the room it has (ArsenalUI 1.3): shorter lines, then the leading done stages as one element a click
            // opens again, then smaller stages, then only the track scrolls sideways.
            var clicked = ar.StageTrack(
                "##stages",
                [.. row.Stages.Select(s => State(s.Mark))],
                new StageTrackOptions { Names = names, Size = StageSize, Collapse = true });
            if (clicked >= 0 && !_ticking && row.Stages[clicked].Mark != RelicMark.Held)
            {
                // The player's own click is the only thing that sends a tick. Clicking the ticked stage takes
                // the tick back; any other stage not held is ticked up to there.
                var stage = row.Stages[clicked];
                Tick(characterId, series.Key, row.Job, stage.Key == row.Ticked ? null : stage.Key);
            }

            // A finished job says nothing more here: its filled stages already say it, and it sits under the
            // folded "done" line.
            if (!row.Done && row.Next is { } next)
            {
                if (beside)
                {
                    ImGui.SameLine(column);
                }
                else
                {
                    // The track ended its line: the next line, in the stages' column.
                    ImGui.SetCursorPosX(left + jobWidth);
                }

                DrawNext(ar, series, row, next);
            }

            ImGui.PopID();
            ar.Divider();
        }
    }

    /// <summary>
    /// "Next stage:" and the pieces by name as a link to the job's row on the website, on one line, so an open row
    /// is as tall as a finished one where it fits beside the track; the row places it under the stages otherwise.
    /// </summary>
    private void DrawNext(ArFrame ar, RelicSeries series, RelicJobRow row, RelicStageMark next)
    {
        ar.RowText(T(LocKeys.RelicNext), ar.Style.TextMuted);
        ImGui.SameLine();
        if (ar.Link($"{string.Join(" + ", next.Items.Select(ItemName))}##next", LinkKind.External, $"{T(LocKeys.RelicWebsite)}  ·  i{next.Ilvl}"))
        {
            var page = German ? "relikte" : "relics";
            _openLink($"{_webAppBase()}/{page}?series={Uri.EscapeDataString(series.Key)}&job={Uri.EscapeDataString(row.Job)}");
        }
    }

    /// <summary>What "Next stage:" and its link take on a line: the label, a gap, the link's icon and text.</summary>
    private float NextWidth(ArFrame ar, RelicStageMark next) =>
        ImGui.CalcTextSize(T(LocKeys.RelicNext)).X + ImGui.GetStyle().ItemSpacing.X
        + ImGui.GetFrameHeight() + ImGui.CalcTextSize(string.Join(" + ", next.Items.Select(ItemName))).X;

    /// <summary>The job's icon and name from the library's job list; the code where the game has no row for it.</summary>
    private void DrawJob(ArFrame ar, string code)
    {
        if (_job(code) is { } job)
        {
            ar.JobBadge(job.Id, showName: true);
        }
        else
        {
            ar.IconLabel(code, FontAwesomeIcon.User);
        }
    }

    /// <summary>The stage's hover text: its number and name, its pieces, its state, and what a click does.</summary>
    private string StageTip(RelicJobRow row, RelicStageMark stage, int number)
    {
        // The catalog names a stage only by its key ("occultum", "zodiac_braves"): shown as a word, with its number.
        var stageName = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(stage.Key.Replace('_', ' '));
        var lines = new List<string> { _localizer.Get(LocKeys.RelicStageHeading, number, stageName, stage.Ilvl) };
        lines.AddRange(stage.Items.Select(ItemName));
        lines.Add(stage.Mark switch
        {
            RelicMark.Held => T(LocKeys.RelicStageHeld),
            RelicMark.Ticked => T(LocKeys.RelicStageTicked),
            _ => T(LocKeys.RelicStageMissing),
        });

        if (stage.Mark != RelicMark.Held)
        {
            lines.Add(stage.Key == row.Ticked ? T(LocKeys.RelicUntickHint) : T(LocKeys.RelicTickHint));
        }

        return string.Join('\n', lines);
    }

    private static StageState State(RelicMark mark) => mark switch
    {
        RelicMark.Held => StageState.Held,
        RelicMark.Ticked => StageState.Ticked,
        _ => StageState.Missing,
    };

    private void Tick(long? characterId, string series, string job, string? stage)
    {
        _ticking = true;
        _message = null;
        _ = Task.Run(async () =>
        {
            try
            {
                var error = await _relics.TickAsync(characterId, series, job, stage, _cts.Token).ConfigureAwait(false);
                if (error is not null)
                {
                    _message = error.Kind == ApiErrorKind.Forbidden
                        ? T(LocKeys.RelicScopeHint)
                        : $"{T(LocKeys.RelicError)} ({error.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? error.Kind.ToString()})";
                }
            }
            catch (OperationCanceledException)
            {
                // closing down
            }
            catch (Exception ex)
            {
                _log.Error($"Relic tick failed: {ex.GetType().Name}.");
            }
            finally
            {
                _ticking = false;
            }
        });
    }

    /// <summary>
    /// The server's name, or the game's where the server has none in this language (it then sends
    /// <c>#&lt;id&gt;</c>). The game's name is in the client's language, which beats a bare number.
    /// </summary>
    private string ItemName(RelicItem item) =>
        !string.IsNullOrEmpty(item.Name) && !item.Name.StartsWith('#') ? item.Name : _gameItemName((int)item.Id);

    /// <inheritdoc />
    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
