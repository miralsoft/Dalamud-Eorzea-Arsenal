#if EORZEA_ARSENAL_DEVTOOLS
using System.Numerics;
using ArsenalUI;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>
/// The developer window: a fixed bar of probes at the top, and everything they produce in one output area at
/// the bottom. Compiled in only when <c>EORZEA_ARSENAL_DEVTOOLS</c> is defined, which comes from a git-ignored
/// local props file, so a released build does not contain this type at all.
/// </summary>
/// <remarks>
/// <para>
/// The shape is deliberate. The first version drew every section inline, one under the other, and finding a
/// value meant scrolling, and reaching a button meant scrolling back. Controls that move are controls somebody
/// hunts for. So the buttons never move and never scroll, and there is exactly one output area. A probe
/// replaces what is in it, the copy button takes what is in it, and the character count says there is
/// something to take.
/// </para>
/// <para>
/// English throughout and not localised. It exists in one build, it is read by whoever works on the plugin,
/// and nearly every line in it is a field name from the payload or the code. A window of its own in the theme
/// (2.0), never a page of the player's main window.
/// </para>
/// </remarks>
public sealed class DevWindow : ArsenalWindow
{
    private readonly IReadOnlyList<(string Label, Func<IReadOnlyList<string>> Run)> _probes;
    private readonly IReadOnlyList<(string Label, Action Run)> _actions;
    private readonly Func<string> _everything;
    private string _output = string.Empty;
    private string _ran = string.Empty;
    private DateTime _copiedAt = DateTime.MinValue;

    /// <summary>Creates the window.</summary>
    /// <param name="ui">The interface library's host.</param>
    /// <param name="probes">Named reports. Running one replaces the output.</param>
    /// <param name="actions">Named side effects: refreshes and samples. They produce no output.</param>
    /// <param name="everything">Every report at once, with a header naming the build.</param>
    public DevWindow(
        ArsenalUi ui,
        IReadOnlyList<(string Label, Func<IReadOnlyList<string>> Run)> probes,
        IReadOnlyList<(string Label, Action Run)> actions,
        Func<string> everything)
        : base(ui, "Eorzea Arsenal · Developer", "dev")
    {
        _probes = probes;
        _actions = actions;
        _everything = everything;
        Size = new Vector2(980f, 640f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new Dalamud.Interface.Windowing.WindowSizeConstraints { MinimumSize = new Vector2(700f, 420f) };
    }

    /// <inheritdoc />
    protected override bool ShowBeforeLogin => true;

    /// <inheritdoc />
    protected override void DrawContent(ArFrame ar)
    {
        ar.Caption("Developer tools. Run a probe, then copy the output.");

        // The things that change state first, on their own line: a probe answers a question, these do something.
        DrawButtons(ar, _actions.Select(a => (a.Label, (Action)(() =>
        {
            // The output is left alone: what the probes print carries the sample time, so a stale answer shows.
            a.Run();
            _ran = $"{a.Label}: triggered";
        }))), ButtonKind.Tonal);

        DrawButtons(ar, _probes.Select(p => (p.Label, (Action)(() =>
        {
            _output = string.Join(Environment.NewLine, p.Run());
            _ran = p.Label;
        }))), ButtonKind.Text);
        ImGui.SameLine();
        if (ar.Button("Everything", ButtonKind.Fill))
        {
            _output = _everything();
            _ran = "Everything";
        }

        ar.Gap();
        if (ar.Button("Copy to clipboard", ButtonKind.Tonal, enabled: _output.Length > 0))
        {
            ImGui.SetClipboardText(_output);
            _copiedAt = DateTime.UtcNow;
        }

        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ar.Caption(_ran.Length > 0 ? $"{_output.Length} characters  ·  {_ran}" : $"{_output.Length} characters");

        // A clipboard write leaves no other trace, so without this the button looks like it did nothing.
        if (DateTime.UtcNow - _copiedAt < TimeSpan.FromSeconds(3))
        {
            ImGui.SameLine();
            ar.Badge("copied", BadgeState.Ok, compact: true);
        }

        ar.Gap();
        var height = Math.Max(120f, ImGui.GetContentRegionAvail().Y);
        var text = _output;
        using var font = ImRaii.PushFont(UiBuilder.MonoFont);
        ImGui.InputTextMultiline("##devOutput", ref text, 64 * 1024, new Vector2(-1f, height), ImGuiInputTextFlags.ReadOnly);
    }

    private static void DrawButtons(ArFrame ar, IEnumerable<(string Label, Action Run)> buttons, ButtonKind kind)
    {
        var first = true;
        foreach (var (label, run) in buttons)
        {
            if (!first)
            {
                ImGui.SameLine();
            }

            first = false;
            if (ar.Button(label, kind))
            {
                run();
            }
        }
    }
}
#endif
