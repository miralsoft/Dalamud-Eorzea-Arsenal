namespace EorzeaArsenal.Core;

/// <summary>The kind of a mechanic on a mit sheet, as the filter chips and the timeline's colours tell them apart.</summary>
public enum MitTagKind
{
    /// <summary>Anything else, untagged included.</summary>
    Other,

    /// <summary>Damage to the whole party.</summary>
    Raidwide,

    /// <summary>A heavy hit on a tank.</summary>
    Tankbuster,
}

/// <summary>Reads a mechanic's tag as the server sends it (<c>raidwide</c>, <c>tankbuster</c>, free text otherwise).</summary>
public static class MitTags
{
    /// <summary>
    /// The kind of a tag: one naming a raid-wide or a tank, in any case and spelling the website allows
    /// (<c>raidwide</c>, <c>Raid-wide</c>, <c>tank buster</c>), else other.
    /// </summary>
    /// <param name="tag">The tag, or <see langword="null"/>.</param>
    /// <returns>The kind.</returns>
    public static MitTagKind Of(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return MitTagKind.Other;
        }

        if (tag.Contains("raid", StringComparison.OrdinalIgnoreCase))
        {
            return MitTagKind.Raidwide;
        }

        return tag.Contains("tank", StringComparison.OrdinalIgnoreCase) ? MitTagKind.Tankbuster : MitTagKind.Other;
    }
}
