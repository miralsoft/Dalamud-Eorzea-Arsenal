namespace EorzeaArsenal.Plugin.Configuration;

/// <summary>How a mit plan was last shown: see <see cref="PluginConfig.TeamsMitView"/>.</summary>
public sealed class MitViewState
{
    /// <summary>Whether every job was shown rather than one.</summary>
    public bool AllJobs { get; set; }

    /// <summary>The phases ticked, one character per phase ("1" ticked, "0" not).</summary>
    public string Phases { get; set; } = string.Empty;

    /// <summary>Whether raidwide mechanics were shown.</summary>
    public bool Raidwide { get; set; } = true;

    /// <summary>Whether tank busters were shown.</summary>
    public bool Tankbuster { get; set; } = true;

    /// <summary>Whether the other mechanics were shown.</summary>
    public bool Other { get; set; }
}
