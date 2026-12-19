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
/// jobs done" and a progress meter, per job its icon and name, its stages as a track (held, ticked by hand,
/// missing) and either "done" or the next stage by name, which opens the job's row on the website. Combat and
/// crafting/gathering are two tabs; "only open" hides finished jobs. Everything shown comes from the server
/// through <see cref="RelicService"/>; a stage is ticked only when the player clicks it.
/// </summary>
public sealed class RelicPage : IMainPage, IDisposable
{
    private const float StageSize = 24f;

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
    private bool _onlyOpen;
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

        ar.Paragraph(T(LocKeys.RelicReminder));
        var mine = _relics.Mine;
        if (!_inventorySyncOn() || mine is { InventorySynced: false })
        {
            ar.Callout(T(LocKeys.RelicOpen), T(LocKeys.RelicInventoryOff), CalloutKind.Warning);
            if (ar.Button(T(LocKeys.OpenSettings), ButtonKind.Tonal))
            {
                _openConfig();
            }
        }

        if (_message is { } message)
        {
            ar.Callout(T(LocKeys.RelicOpen), message, CalloutKind.Warning);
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

        ar.Gap();
        ar.Tabs("##relicTabs", ref _tab, [T(LocKeys.RelicCombat), T(LocKeys.RelicCraft)]);
        ar.Switch(T(LocKeys.RelicOnlyOpen), ref _onlyOpen);
        DrawLegend(ar);
        ar.Gap();

        var kind = _tab == 0 ? "combat" : "craft";
        foreach (var series in RelicService.NewestFirst(catalog.Series.Where(s => string.Equals(s.Kind, kind, StringComparison.Ordinal))))
        {
            var progress = mine?.Series.FirstOrDefault(s => s.Key == series.Key);
            var count = progress is null
                ? null
                : _localizer.Get(progress.Of == 1 ? LocKeys.RelicSeriesCountOne : LocKeys.RelicSeriesCountMany, progress.Done, progress.Of);
            // The section shows its title as given, so the identity goes on the ID stack, not into the title.
            ImGui.PushID(series.Key);
            var open = ar.Section(series.Name ?? series.Key, defaultOpen: false, badge: count);
            ImGui.PopID();
            if (progress is not null)
            {
                ar.ProgressMeter(progress.Of > 0 ? Math.Clamp(progress.Done / (float)progress.Of, 0f, 1f) : 0f);
            }

            if (open)
            {
                DrawSeries(ar, series, progress, characterId);
            }

            ar.Gap();
        }
    }

    /// <summary>The three marks with their names, drawn with the same track as the stages, and the hint.</summary>
    private void DrawLegend(ArFrame ar)
    {
        LegendItem(ar, "held", StageState.Held, T(LocKeys.RelicLegendHeld));
        ImGui.SameLine();
        LegendItem(ar, "ticked", StageState.Ticked, T(LocKeys.RelicLegendTicked));
        ImGui.SameLine();
        LegendItem(ar, "missing", StageState.Missing, T(LocKeys.RelicLegendMissing));
        ar.Caption(T(LocKeys.RelicLegendHint));
    }

    private static void LegendItem(ArFrame ar, string id, StageState state, string label)
    {
        ar.StageTrack($"##legend.{id}", [state], size: 16f);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ar.Caption(label);
    }

    private void DrawSeries(ArFrame ar, RelicSeries series, MyRelicSeries? progress, long? characterId)
    {
        var rows = RelicService.Rows(series, progress).Where(r => !_onlyOpen || !r.Done).ToList();
        if (rows.Count == 0)
        {
            return;
        }

        // Three columns by position: the job, the stages, what comes next.
        var left = ImGui.GetCursorPosX();
        var jobWidth = ar.Px(200f);
        var mostStages = rows.Max(r => r.Stages.Count);
        var stagesWidth = ar.Px(((StageSize + (ar.Style.SpaceUnit * 3f)) * mostStages) + 12f);
        foreach (var row in rows)
        {
            ImGui.PushID($"{series.Key}.{row.Job}");
            DrawJob(ar, row.Job);

            ImGui.SameLine(left + jobWidth);
            var names = row.Stages.Select((s, i) => StageTip(row, s, i + 1)).ToList();
            var clicked = ar.StageTrack("##stages", [.. row.Stages.Select(s => State(s.Mark))], names, StageSize);
            if (clicked >= 0 && !_ticking && row.Stages[clicked].Mark != RelicMark.Held)
            {
                // The player's own click is the only thing that sends a tick. Clicking the ticked stage takes
                // the tick back; any other stage not held is ticked up to there.
                var stage = row.Stages[clicked];
                Tick(characterId, series.Key, row.Job, stage.Key == row.Ticked ? null : stage.Key);
            }

            ImGui.SameLine(left + jobWidth + stagesWidth);
            if (row.Done)
            {
                ar.Badge(T(LocKeys.RelicDone), BadgeState.Ok, compact: true);
            }
            else if (row.Next is { } next)
            {
                DrawNext(ar, series, row, next);
            }

            ImGui.PopID();
            ar.Divider();
        }
    }

    /// <summary>"Next:" and the pieces by name, wrapped, as a link to the job's row on the website.</summary>
    private void DrawNext(ArFrame ar, RelicSeries series, RelicJobRow row, RelicStageMark next)
    {
        ImGui.BeginGroup();
        ar.Caption(T(LocKeys.RelicNext));

        // Wrapped: a paladin's stage names two pieces, and on one line the shield ran out of the page.
        ar.Paragraph(string.Join(" + ", next.Items.Select(ItemName)), ar.Style.AccentText);
        ImGui.EndGroup();
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ar.Tooltip($"{T(LocKeys.RelicWebsite)}  ·  i{next.Ilvl}");
        }

        if (ImGui.IsItemClicked())
        {
            var page = German ? "relikte" : "relics";
            _openLink($"{_webAppBase()}/{page}?series={Uri.EscapeDataString(series.Key)}&job={Uri.EscapeDataString(row.Job)}");
        }
    }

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
