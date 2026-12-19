using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Core;

/// <summary>
/// Words for a team's line-up, from the server's numbers and nothing else.
/// </summary>
/// <remarks>
/// <para>
/// Formatting only. What is missing is computed by the server and is the same number the website shows,
/// so this never derives a count, never adds the roles up and never works one out from a target and a
/// missing figure. It picks the words and the singular or plural, and that is all.
/// </para>
/// <para>
/// Two rules from the contract are enforced here rather than at the call site: a team where nothing is
/// missing says nothing at all; and a server that sends no summary is not a team that lacks nothing, so it
/// says nothing too rather than "complete". The written-out form per role that stood under the picker was
/// dropped in the 2.0 review: it said the same as the picker's entry right above it.
/// </para>
/// </remarks>
public static class LineupText
{
    /// <summary>What is missing, as a short list: <c>1 Tank, 2 DPS</c>.</summary>
    /// <param name="missing">The server's missing counts per role.</param>
    /// <param name="loc">The localizer.</param>
    /// <returns>The list, or <see langword="null"/> when nothing is missing or nothing was sent.</returns>
    public static string? MissingList(RoleCounts? missing, ILocalizer loc)
    {
        if (missing is null)
        {
            return null;
        }

        var parts = new List<string>(3);
        Add(parts, missing.Tank, LocKeys.TeamsRoleTankCountOne, LocKeys.TeamsRoleTankCountMany, loc);
        Add(parts, missing.Healer, LocKeys.TeamsRoleHealerCountOne, LocKeys.TeamsRoleHealerCountMany, loc);
        Add(parts, missing.Dps, LocKeys.TeamsRoleDpsCountOne, LocKeys.TeamsRoleDpsCountMany, loc);
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>The short form for the team picker: <c>Test Static · fehlt 1 Tank, 2 DPS</c>.</summary>
    /// <param name="name">The team name.</param>
    /// <param name="summary">The team's line-up summary, if the server sent one.</param>
    /// <param name="loc">The localizer.</param>
    /// <returns>The label; just the name when nothing is missing.</returns>
    public static string TeamLabel(string name, LineupSummary? summary, ILocalizer loc) =>
        MissingList(summary?.Missing, loc) is { } list
            ? loc.Get(LocKeys.TeamsLineupTeamMissing, name, list)
            : name;

    /// <summary>Adds one role to the short list when something is missing in it.</summary>
    private static void Add(List<string> parts, int missing, string one, string many, ILocalizer loc)
    {
        if (missing > 0)
        {
            parts.Add(loc.Get(missing == 1 ? one : many, missing));
        }
    }
}
