using ArsenalUI;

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

    /// <summary>
    /// True while the page asks something that is asked only once, so leaving it unseen would use the question up:
    /// Escape does not close the window then, and folding it does not count as leaving.
    /// </summary>
    bool AsksOnce => false;

    /// <summary>True when something asked for this page while it was not shown.</summary>
    bool Requested => false;

    /// <summary>Forgets a request once the main window has taken it.</summary>
    void ClearRequest()
    {
    }
}
