using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Plugin.Services;
using UiLog = ArsenalUI.Core.Text.LogBuffer;
using UiLogLevel = ArsenalUI.Core.Text.LogLevel;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The log page: the plugin's recent messages (status codes, request ids, errors, never secrets, R22), with
/// copy to clipboard and clear, so a player can share them for support. ArsenalUI's log view brings the
/// level filter and the search.
/// </summary>
/// <remarks>
/// The plugin's own <see cref="LogBuffer"/> is written from any thread; the library's view is not made for
/// that, so this page copies the entries over on the draw thread whenever the plugin's buffer has changed.
/// </remarks>
public sealed class LogPage : IMainPage
{
    private readonly LogBuffer _buffer;
    private readonly Localizer _localizer;
    private readonly UiLog _view = new(300);
    private long _copied = -1;

    /// <summary>Creates the page.</summary>
    /// <param name="buffer">The shared log buffer.</param>
    /// <param name="localizer">UI string resolver.</param>
    public LogPage(LogBuffer buffer, Localizer localizer)
    {
        _buffer = buffer;
        _localizer = localizer;
    }

    /// <inheritdoc />
    public void Draw(ArFrame ar)
    {
        var version = _buffer.Version;
        if (version != _copied)
        {
            _copied = version;
            _view.Clear();
            foreach (var entry in _buffer.Snapshot())
            {
                _view.Add(new ArsenalUI.Core.Text.LogEntry(new DateTimeOffset(entry.Time), Level(entry.Level), entry.Message));
            }
        }

        if (_view.Count == 0)
        {
            ar.EmptyState(_localizer.Get(LocKeys.OpenLog), _localizer.Get(LocKeys.LogEmpty), FontAwesomeIcon.ClipboardList);
            return;
        }

        // The library's log view (1.2.0): newest first (operator), lines that wrap, selection with Ctrl+C, copy and
        // a clear that asks twice. It fills what is left of the page; its height is given unscaled.
        var height = MathF.Max(160f, (ImGui.GetContentRegionAvail().Y - (ImGui.GetFrameHeightWithSpacing() * 2f)) / ar.Scale);
        ar.LogView("##log", _view, new LogViewOptions { Height = height, NewestFirst = true, Wrap = true, AllowClear = true });

        // Its clear empties the view's copy; the plugin's own buffer follows, or the lines would come back.
        if (_view.Count == 0)
        {
            _buffer.Clear();
        }
    }

    private static UiLogLevel Level(LogLevel level) => level switch
    {
        LogLevel.Error => UiLogLevel.Error,
        LogLevel.Warning => UiLogLevel.Warning,
        LogLevel.Debug => UiLogLevel.Debug,
        _ => UiLogLevel.Info,
    };
}
