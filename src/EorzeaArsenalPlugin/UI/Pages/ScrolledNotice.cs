using ArsenalUI;
using Dalamud.Bindings.ImGui;

namespace EorzeaArsenal.Plugin.UI.Pages;

/// <summary>
/// The outcome a page writes at its top, said as a toast as well while that place is scrolled out of view: a refused
/// click far down the page otherwise looks as if it did nothing. Drawing thread only.
/// </summary>
internal sealed class ScrolledNotice
{
    private string? _said;

    /// <summary>Call right before the notice is drawn, on every frame, also without one.</summary>
    /// <param name="message">The notice, or null for none.</param>
    /// <param name="kind">The toast's kind.</param>
    /// <param name="toast">Shows a toast.</param>
    public void Show(string? message, ToastKind kind, Action<string, ToastKind>? toast)
    {
        if (string.Equals(message, _said, StringComparison.Ordinal))
        {
            return;
        }

        _said = message;
        if (message is not null && ImGui.GetCursorScreenPos().Y < ImGui.GetWindowPos().Y)
        {
            toast?.Invoke(message, kind);
        }
    }
}
