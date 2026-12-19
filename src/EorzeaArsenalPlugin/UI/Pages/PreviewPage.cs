using ArsenalUI;
using Dalamud.Interface;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Gear;
using EorzeaArsenal.Localization;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The "Preview" tab of the Gear page, read-only "what will be sent": reads the current gearsets, sanitizes
/// them the same way a push does, and lists them. Kept out of the overview so that stays purely actionable
/// (R11: no domain logic here; it only reads via <see cref="IGearSource"/> and formats).
/// </summary>
public sealed class PreviewPage : IMainPage
{
    private readonly IGearSource _gearSource;
    private readonly Localizer _localizer;
    private readonly ILog _log;

    private volatile PreviewLine[] _lines = [];
    private volatile bool _ran;
    private volatile bool _running;
    private bool _requested;

    /// <summary>Creates the page.</summary>
    /// <param name="gearSource">Gear source read for the preview.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="log">Diagnostics sink.</param>
    public PreviewPage(IGearSource gearSource, Localizer localizer, ILog log)
    {
        _gearSource = gearSource;
        _localizer = localizer;
        _log = log;
    }

    /// <inheritdoc />
    public bool Requested => _requested;

    private string T(string key) => _localizer.Get(key);

    private string Items(int count) => count == 1 ? T(LocKeys.PreviewItemsOne) : _localizer.Get(LocKeys.PreviewItemsMany, count);

    /// <summary>The job's game icon for a job code ("PLD"), or null for a code the library does not know.</summary>
    private static uint? JobIcon(string code) =>
        ArsenalUI.Core.Game.Jobs.All.FirstOrDefault(j => string.Equals(j.Abbreviation, code, StringComparison.OrdinalIgnoreCase))?.IconId;

    /// <summary>One row of the preview: its text and the job's icon, if known.</summary>
    /// <param name="Text">The row's text.</param>
    /// <param name="JobIcon">The job's game icon id, or null.</param>
    private sealed record PreviewLine(string Text, uint? JobIcon);

    /// <summary>Asks the main window to show this page; showing it runs the preview, as opening the window did.</summary>
    public void Open() => _requested = true;

    /// <inheritdoc />
    public void ClearRequest() => _requested = false;

    /// <inheritdoc />
    public void OnShow() => Prepare();

    /// <summary>(Re-)runs the preview, what opening the 1.x window did.</summary>
    public void Prepare() => Refresh();

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        if (ar.Button(T(LocKeys.PreviewButton), ButtonKind.Tonal, enabled: !_running))
        {
            Refresh();
        }

        ar.Divider();

        if (_running)
        {
            ar.Caption(T(LocKeys.TeamsLoading));
            ar.Skeleton(3);
            return;
        }

        if (!_ran)
        {
            return;
        }

        var lines = _lines;
        if (lines.Length == 0)
        {
            ar.EmptyState(T(LocKeys.PreviewButton), T(LocKeys.PreviewEmpty), FontAwesomeIcon.Eye);
            return;
        }

        using (ar.Card(_localizer.Get(lines.Length == 1 ? LocKeys.PreviewHeaderOne : LocKeys.PreviewHeader, lines.Length)))
        {
            // The job's own icon says which set a row is at a glance; the same shirt on every row said nothing.
            foreach (var line in lines)
            {
                if (line.JobIcon is { } icon)
                {
                    ar.IconLabel(line.Text, gameIcon: icon);
                }
                else
                {
                    ar.IconLabel(line.Text, FontAwesomeIcon.Tshirt);
                }
            }
        }
    }

    private void Refresh()
    {
        if (_running)
        {
            return;
        }

        _running = true;
        _ = Task.Run(async () =>
        {
            try
            {
                var data = await _gearSource.ReadAsync(CancellationToken.None).ConfigureAwait(false);
                if (data is null)
                {
                    _lines = [];
                    return;
                }

                // Numbered from one, as the game's gearset list and the BiS page count; the wire index counts from zero.
                var clean = GearSanitizer.Sanitize(data);
                _lines = clean.Gearsets
                    .Select(g => new PreviewLine(
                        $"#{g.GearIndex + 1} {g.Job}{(string.IsNullOrEmpty(g.Name) ? string.Empty : $" · {g.Name}")} · {Items(g.Items.Count)}",
                        JobIcon(g.Job)))
                    .ToArray();
            }
            catch (Exception ex)
            {
                _log.Error($"Preview failed: {ex.GetType().Name}.");
                _lines = [];
            }
            finally
            {
                _ran = true;
                _running = false;
            }
        });
    }
}
