using ArsenalUI;
using Dalamud.Interface.Windowing;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>What the main window shows on one page or one tab of a page.</summary>
public interface IMainPage
{
    /// <summary>Draws the page's content inside the main window.</summary>
    /// <param name="ar">The frame scope of the main window.</param>
    void Draw(ArFrame ar);

    /// <summary>The page comes into view: the moment the reads that hang on opening a view happen.</summary>
    void OnShow()
    {
    }

    /// <summary>The page leaves the view.</summary>
    void OnHide()
    {
    }

    /// <summary>True when the page has finished and the window should go back to the overview.</summary>
    bool Finished => false;

    /// <summary>True when something asked for this page while it was not shown.</summary>
    bool Requested => false;

    /// <summary>Forgets a request once the main window has taken it.</summary>
    void ClearRequest()
    {
    }
}

/// <summary>
/// A window of 1.x shown as a page while the migration runs (step 2): no longer registered with the window
/// system, opened, drawn and closed by the main window. Its own <c>IsOpen</c> carries the two signals the
/// window already gives: set while hidden, it asks to be shown; cleared while shown, it has finished.
/// </summary>
/// <param name="window">The window.</param>
/// <param name="onShow">Run before the window opens, for example to read current values.</param>
public sealed class HostedWindowPage(Window window, Action? onShow = null) : IMainPage
{
    /// <inheritdoc />
    public bool Finished => !window.IsOpen;

    /// <inheritdoc />
    public bool Requested => window.IsOpen;

    /// <inheritdoc />
    public void Draw(ArFrame ar) => window.Draw();

    /// <inheritdoc />
    public void OnShow()
    {
        onShow?.Invoke();
        window.IsOpen = true;
        window.OnOpen();
    }

    /// <inheritdoc />
    public void OnHide()
    {
        window.IsOpen = false;
        window.OnClose();
    }

    /// <inheritdoc />
    public void ClearRequest() => window.IsOpen = false;
}
