using System.Globalization;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Localization;

namespace EorzeaArsenal.Core;

/// <summary>
/// Short count lines for the Teams page, from the server's numbers: only the parts that are not zero, each in
/// the singular or the plural, joined in a fixed order. A line where everything is zero says nothing.
/// </summary>
/// <remarks>
/// Formatting only, as <see cref="LineupText"/>: no count is worked out here except the remainder of a group
/// whose size the server sends with its parts.
/// </remarks>
public static class CountsText
{
    private const string Separator = " · ";

    /// <summary>The answers to a date or a poll option: <c>Ja 5 · Nein 1 · Offen 2</c>.</summary>
    /// <param name="yes">The yes answers.</param>
    /// <param name="maybe">The maybe answers.</param>
    /// <param name="no">The no answers.</param>
    /// <param name="open">Those who have not answered; 0 where the total is not known.</param>
    /// <param name="loc">The localizer.</param>
    /// <returns>The line, or <see langword="null"/> when every count is zero.</returns>
    public static string? Answers(int yes, int maybe, int no, int open, ILocalizer loc)
    {
        var parts = new List<string>(4);
        AddOne(parts, yes, LocKeys.TeamsCountYes, loc);
        AddOne(parts, maybe, LocKeys.TeamsCountMaybe, loc);
        AddOne(parts, no, LocKeys.TeamsCountNo, loc);
        AddOne(parts, open, LocKeys.TeamsCountOpen, loc);
        return parts.Count == 0 ? null : string.Join(Separator, parts);
    }

    /// <summary>
    /// The core at the start of an event: <c>3 können, 1 Woche offen, 1 ohne Angabe</c>. Whoever of the group
    /// is in none of the four counts said nothing for that half hour and is counted as "no entry".
    /// </summary>
    /// <param name="counts">The server's counts at the start.</param>
    /// <param name="loc">The localizer.</param>
    /// <returns>The parts, or <see langword="null"/> when the group is empty.</returns>
    public static string? AtStart(HalfHourCounts counts, ILocalizer loc)
    {
        ArgumentNullException.ThrowIfNull(counts);
        var parts = new List<string>(5);
        AddPair(parts, counts.Can, LocKeys.TimesCanOne, LocKeys.TimesCanMany, loc);
        AddOne(parts, counts.Maybe, LocKeys.TimesIfNeeded, loc);
        AddOne(parts, counts.Unclear, LocKeys.TimesUnclear, loc);
        AddPair(parts, counts.Cannot, LocKeys.TimesCannotOne, LocKeys.TimesCannotMany, loc);
        AddOne(parts, counts.Size - counts.Can - counts.Maybe - counts.Unclear - counts.Cannot, LocKeys.TimesNoEntry, loc);
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>A member's farm state: <c>5 fehlen · 6 nur anlegen</c>.</summary>
    /// <param name="missing">Pieces still to get.</param>
    /// <param name="toEquip">Pieces held and only waiting to be put on.</param>
    /// <param name="loc">The localizer.</param>
    /// <returns>The line, or <see langword="null"/> when nothing is left to do.</returns>
    public static string? Farm(int missing, int toEquip, ILocalizer loc)
    {
        var parts = new List<string>(2);
        AddPair(parts, missing, LocKeys.TeamsFarmMissingOne, LocKeys.TeamsFarmMissingMany, loc);
        AddPair(parts, toEquip, LocKeys.TeamsFarmEquipOne, LocKeys.TeamsFarmEquipMany, loc);
        return parts.Count == 0 ? null : string.Join(Separator, parts);
    }

    /// <summary>
    /// Have against need in the plugin's one count form, "0 von 20.000", the numbers grouped in the reader's
    /// language. The have is capped at the need as on the gear pages: "1.641 von 825" read as nonsense, and what
    /// is held beyond the need is not what a have/need count answers.
    /// </summary>
    /// <param name="have">How many are held.</param>
    /// <param name="need">How many are needed.</param>
    /// <param name="loc">The localizer.</param>
    /// <returns>The count as text.</returns>
    public static string Of(long have, long need, ILocalizer loc)
    {
        ArgumentNullException.ThrowIfNull(loc);
        var culture = CultureInfo.GetCultureInfo(loc.Language == Localizer.German ? "de-DE" : "en-US");
        var top = Math.Max(0L, need);
        return loc.Get(LocKeys.BisCountOf, Math.Clamp(have, 0L, top).ToString("N0", culture), top.ToString("N0", culture));
    }

    private static void AddOne(List<string> parts, int count, string key, ILocalizer loc)
    {
        if (count > 0)
        {
            parts.Add(loc.Get(key, count));
        }
    }

    private static void AddPair(List<string> parts, int count, string one, string many, ILocalizer loc)
    {
        if (count > 0)
        {
            parts.Add(loc.Get(count == 1 ? one : many, count));
        }
    }
}
