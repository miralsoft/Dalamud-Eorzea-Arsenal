namespace EorzeaArsenal.Plugin.Configuration;

/// <summary>How much the plugin writes to the Dalamud log.</summary>
public enum LogVerbosity
{
    /// <summary>Only warnings and errors.</summary>
    Quiet = 0,

    /// <summary>Informational messages, warnings and errors (default).</summary>
    Normal = 1,

    /// <summary>Everything (reserved for future debug detail).</summary>
    Verbose = 2,
}

/// <summary>Where the BiS information for a hovered item is shown.</summary>
public enum BisTooltipPlacement
{
    /// <summary>In the plugin's own window docked to the game's tooltip (the default, as before 1.3.0).</summary>
    Overlay = 0,

    /// <summary>Appended to the game's own item tooltip, below its description.</summary>
    Tooltip = 1,

    /// <summary>Both: the short form in the game's tooltip and the full one in the window.</summary>
    Both = 2,
}

/// <summary>How the Gear vs BiS page shows the sets (2.0: one choice instead of two checkboxes).</summary>
public enum BisViewMode
{
    /// <summary>Every set slot by slot, with the filter (the default).</summary>
    List = 0,

    /// <summary>One de-duplicated list of what is still to get over the shown sets.</summary>
    Shopping = 1,

    /// <summary>Every set as the character-screen grid.</summary>
    Grid = 2,
}

/// <summary>
/// Per-character push opt-in. The plugin records each character it sees (keyed by its
/// privacy-preserving <c>cid_hash</c>, never the raw ContentId) so the user can choose which of
/// their characters may be pushed (briefing §7).
/// </summary>
[Serializable]
public sealed class CharacterOptIn
{
    /// <summary>Character full name (for display only).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Home world name (for display only).</summary>
    public string World { get; set; } = string.Empty;

    /// <summary>Whether this character may be pushed.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// The main window's stored state (2.0), in the shape ArsenalUI's <c>WindowState</c> has. Kept as a type of
/// our own so the configuration file never names a type of the interface library.
/// </summary>
public sealed class MainWindowLayout
{
    /// <summary>Folded to the small bar.</summary>
    public bool Compact { get; set; }

    /// <summary>The unfolded width; 0 before the first resize.</summary>
    public float Width { get; set; }

    /// <summary>The unfolded height; 0 before the first resize.</summary>
    public float Height { get; set; }

    /// <summary>Whether the side column is open.</summary>
    public bool ContextOpen { get; set; } = true;

    /// <summary>Pinned in place.</summary>
    public bool Pinned { get; set; }

    /// <summary>The background opacity the player chose, or none.</summary>
    public float? Opacity { get; set; }

    /// <summary>The navigation rail folded to icons.</summary>
    public bool NavFolded { get; set; }

    /// <summary>The page last shown, by name, because the rail's positions change with what is offered.</summary>
    public string Page { get; set; } = string.Empty;
}

/// <summary>
/// Where the launcher icon sits and whether it is shown (2.0), in the shape ArsenalUI's <c>LauncherState</c> has,
/// kept as a type of our own so the configuration file never names a type of the interface library.
/// </summary>
public sealed class LauncherLayout
{
    /// <summary>Horizontal position on the screen.</summary>
    public float X { get; set; }

    /// <summary>Vertical position on the screen.</summary>
    public float Y { get; set; }

    /// <summary>Hidden by the player.</summary>
    public bool Hidden { get; set; }

    /// <summary>Attached to its anchor.</summary>
    public bool Anchored { get; set; }

    /// <summary>Locked in place by the player (ArsenalUI 1.2.0): it cannot be dragged.</summary>
    public bool Locked { get; set; }
}
