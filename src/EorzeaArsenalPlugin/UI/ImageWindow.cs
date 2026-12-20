using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Services;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// Shows one content-hub image on demand, scaled to the (resizable) window: content-hub images can be large,
/// so they are opened here on click rather than drawn inline. Downloads the bytes via <see cref="TeamsService"/>
/// (bearer) and builds a texture; the image fits the window on both axes. One image at a time.
/// </summary>
/// <remarks>
/// A window of its own in the theme (2.0): an image is looked at beside the team page it came from, at a size
/// the player chooses.
/// </remarks>
public sealed class ImageWindow : ArsenalWindow, IDisposable
{
    private readonly TeamsService _teams;
    private readonly ITextureProvider _textures;
    private readonly Localizer _localizer;
    private readonly ILog _log;
    private IDalamudTextureWrap? _wrap;
    private volatile bool _loading;
    private volatile bool _failed;
    private long _teamId;
    private long _resourceId;
    private bool _fitPending;
    private bool _fitApplied;

    /// <summary>Creates the window.</summary>
    /// <param name="ui">The interface library's host.</param>
    /// <param name="teams">Teams service (downloads the resource bytes).</param>
    /// <param name="textures">Builds the texture from the bytes.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="log">Diagnostics sink.</param>
    public ImageWindow(ArsenalUi ui, TeamsService teams, ITextureProvider textures, Localizer localizer, ILog log)
        : base(ui, "Eorzea Arsenal", "image")
    {
        // The title is the file name: its case is kept, not set in capitals (2.0 review).
        KeepTitleCase = true;
        ShowWindowMenu = false;
        _teams = teams;
        _textures = textures;
        _localizer = localizer;
        _log = log;
        Size = new Vector2(900f, 640f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new Dalamud.Interface.Windowing.WindowSizeConstraints { MinimumSize = new Vector2(320f, 240f) };
    }

    /// <summary>Opens the window for one image, loading it if it is not the one already shown.</summary>
    /// <param name="teamId">The team.</param>
    /// <param name="resourceId">The resource.</param>
    /// <param name="title">Its title, shown in the title bar.</param>
    public void Open(long teamId, long resourceId, string? title)
    {
        Title = string.IsNullOrEmpty(title) ? "Eorzea Arsenal" : title;
        if (_teamId != teamId || _resourceId != resourceId || (_wrap is null && !_loading))
        {
            _teamId = teamId;
            _resourceId = resourceId;
            _wrap?.Dispose();
            _wrap = null;
            _failed = false;
            Load();
        }

        IsOpen = true;
    }

    /// <inheritdoc />
    protected override void DrawContent(ArFrame ar)
    {
        if (_loading)
        {
            ar.Spinner();
            return;
        }

        if (_failed)
        {
            ar.EmptyState(Title, _localizer.Get(LocKeys.TeamsErrorGeneric), FontAwesomeIcon.Image);
            return;
        }

        if (_wrap is not { Width: > 0, Height: > 0 } wrap)
        {
            return;
        }

        // Like an image viewer: the window opens fitted to the picture (at most 80 % of the screen), the picture
        // then follows the window, keeps its aspect ratio, sits in the middle, and a small picture is not blown up
        // past twice its own size, where it would only turn blurry.
        FitWindowOnce(wrap);
        var avail = ImGui.GetContentRegionAvail();
        var scale = Math.Min(Math.Min(Math.Max(32f, avail.X) / wrap.Width, Math.Max(32f, avail.Y) / wrap.Height), 2f);
        var size = new Vector2(wrap.Width * scale, wrap.Height * scale);
        var cursor = ImGui.GetCursorPos();
        ImGui.SetCursorPos(cursor + new Vector2(Math.Max(0f, (avail.X - size.X) / 2f), Math.Max(0f, (avail.Y - size.Y) / 2f)));
        ImGui.Image(wrap.Handle, size);
    }

    /// <summary>Sizes the window to a newly loaded picture for one frame, then leaves the size to the player.</summary>
    private void FitWindowOnce(IDalamudTextureWrap wrap)
    {
        if (_fitApplied)
        {
            _fitApplied = false;
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        if (!_fitPending)
        {
            return;
        }

        _fitPending = false;
        _fitApplied = true;
        var screen = ImGui.GetMainViewport().Size * 0.8f;
        var chrome = new Vector2(48f, 110f) * ImGuiHelpers.GlobalScale;
        var fit = Math.Min(1f, Math.Min((screen.X - chrome.X) / wrap.Width, (screen.Y - chrome.Y) / wrap.Height));
        Size = (new Vector2(wrap.Width, wrap.Height) * fit / ImGuiHelpers.GlobalScale) + new Vector2(48f, 110f);
        SizeCondition = ImGuiCond.Always;
    }

    private void Load()
    {
        _loading = true;
        var teamId = _teamId;
        var resourceId = _resourceId;
        _ = Task.Run(async () =>
        {
            IDalamudTextureWrap? result = null;
            try
            {
                var res = await _teams.GetResourceFileAsync(teamId, resourceId, CancellationToken.None).ConfigureAwait(false);
                if (res.IsSuccess && res.Value is { Bytes.Length: > 0 } file)
                {
                    result = await _textures.CreateFromImageAsync(file.Bytes).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                _log.Error($"Image window load failed: {ex.GetType().Name}.");
            }
            finally
            {
                _wrap = result;
                _fitPending = result is not null;
                _failed = result is null;
                _loading = false;
            }
        });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _wrap?.Dispose();
        _wrap = null;
    }
}
