using EorzeaArsenal.Model;

namespace EorzeaArsenal.Core;

/// <summary>The tab of a team where something waits for the player.</summary>
public enum WaitingTab
{
    /// <summary>One-off events the player has not answered.</summary>
    Events,

    /// <summary>Polls waiting for an answer or ready to settle.</summary>
    Times,

    /// <summary>Join requests, counted on the line-up.</summary>
    Lineup,
}

/// <summary>
/// Where the overview's team to-do leads: the first team, in the selector's order, where something waits, and
/// in it the first tab with something open (events before polls before join requests; 2.0 review).
/// </summary>
public static class WaitingJump
{
    /// <summary>Picks the team and the tab.</summary>
    /// <param name="teamIds">The teams in the selector's order.</param>
    /// <param name="counts">What waits in a team, or null.</param>
    /// <param name="timesOffered">Whether the times tab is offered.</param>
    /// <param name="lineupOffered">Whether a team offers the line-up tab.</param>
    /// <returns>The team and tab, or null when nothing waits anywhere the plugin can show.</returns>
    public static (long TeamId, WaitingTab Tab)? Pick(
        IReadOnlyList<long> teamIds,
        Func<long, WaitingCounts?> counts,
        bool timesOffered,
        Func<long, bool> lineupOffered)
    {
        ArgumentNullException.ThrowIfNull(teamIds);
        ArgumentNullException.ThrowIfNull(counts);
        ArgumentNullException.ThrowIfNull(lineupOffered);
        foreach (var id in teamIds)
        {
            if (counts(id) is not { } c)
            {
                continue;
            }

            if (c.Termine > 0)
            {
                return (id, WaitingTab.Events);
            }

            if (timesOffered && c.Zeiten > 0)
            {
                return (id, WaitingTab.Times);
            }

            if (c.Members > 0 && lineupOffered(id))
            {
                return (id, WaitingTab.Lineup);
            }
        }

        return null;
    }
}
