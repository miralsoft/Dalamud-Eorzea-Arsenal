using System.Globalization;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Core;

/// <summary>How a goal line in an item's tooltip is coloured.</summary>
public enum GoalHintTone
{
    /// <summary>The tooltip's own text colour.</summary>
    Plain,

    /// <summary>Reached, enough, done.</summary>
    Good,

    /// <summary>Still missing.</summary>
    Missing,
}

/// <summary>One line of the goals block in an item's tooltip.</summary>
/// <param name="Text">The line, already translated.</param>
/// <param name="Tone">Its colour.</param>
public sealed record GoalHintLine(string Text, GoalHintTone Tone);

/// <summary>
/// What an item's tooltip says about the player's goals (agreed with the operator, 2026-11-28): for an item
/// that is a goal, that it is one and how far it is; for an item one of the open goals costs (the totem the
/// wings are bought with), which goals need it and what is still missing. Every number is the server's, from
/// the goals last read; nothing is worked out here.
/// </summary>
public static class GoalHints
{
    /// <summary>The lines for one item, empty when it is neither a goal nor a cost of one.</summary>
    /// <param name="mine">The goals last read, or <see langword="null"/>.</param>
    /// <param name="itemId">The hovered item, without the HQ or collectable offset.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <returns>The lines, in order.</returns>
    public static IReadOnlyList<GoalHintLine> For(MyGoals? mine, long itemId, Localizer localizer)
    {
        if (mine is null || itemId <= 0)
        {
            return [];
        }

        var culture = localizer.Language == Localizer.German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");
        string N(long value) => value.ToString("N0", culture);

        var lines = new List<GoalHintLine>();
        if (mine.Goals.FirstOrDefault(g => g.Item?.Id == itemId) is { } goal)
        {
            var collect = string.Equals(goal.Purpose, GoalPurposes.Collect, StringComparison.Ordinal);
            if (goal.Done is { } done)
            {
                var why = done.By switch
                {
                    "hand" => localizer.Get(LocKeys.GoalDoneHand),
                    "learned" => localizer.Get(LocKeys.GoalDoneLearned),
                    "held" => localizer.Get(LocKeys.GoalDoneHeld),
                    _ => null,
                };
                var text = localizer.Get(LocKeys.GoalTooltipDone);
                lines.Add(new GoalHintLine(why is null ? text : $"{text} · {why}", GoalHintTone.Good));
                return WithCost(lines, mine, itemId, localizer, N);
            }

            var head = localizer.Get(LocKeys.GoalTooltipIsGoal);
            lines.Add(new GoalHintLine(collect && goal.Learnable ? $"{head} · {localizer.Get(LocKeys.GoalPurposeCollect)}" : head, GoalHintTone.Plain));

            if (goal.Unused)
            {
                lines.Add(new GoalHintLine(localizer.Get(LocKeys.GoalUnused), GoalHintTone.Good));
            }
            else if ((collect || !goal.Learnable) && goal.Qty > 1)
            {
                lines.Add(new GoalHintLine(
                    localizer.Get(LocKeys.GoalHeldOf, N(goal.Held), N(goal.Qty)),
                    goal.Held >= goal.Qty ? GoalHintTone.Good : GoalHintTone.Missing));
            }

            foreach (var cost in goal.Progress?.Cost ?? [])
            {
                lines.Add(CostLine($"{localizer.Get(LocKeys.BisCountOf, N(cost.Have), N(cost.Need))} {cost.Name}", cost.Missing, localizer, N));
            }

            // The item is a goal of a team too: the server shows it once, on the own goal.
            if (goal.AlsoTeam.Count > 0)
            {
                lines.Add(new GoalHintLine(localizer.Get(LocKeys.GoalAlsoTeam, string.Join(", ", goal.AlsoTeam)), GoalHintTone.Plain));
            }
        }

        // A goal of the character's teams (agreed with the operator, 2026-11-29): the team and this character's state.
        foreach (var team in mine.TeamGoals.Where(t => t.Item?.Id == itemId))
        {
            var participant = team.Participants.FirstOrDefault();
            var name = team.Team?.Name ?? string.Empty;
            (string Text, GoalHintTone Tone)? state = participant is null ? null : TeamGoalText.State(participant, localizer);
            var head = localizer.Get(LocKeys.GoalTeamOf, name);
            lines.Add(new GoalHintLine(state is null ? head : $"{head} · {state.Value.Text}", state?.Tone ?? GoalHintTone.Plain));
            if (participant is not null && string.Equals(participant.State, TeamGoalStates.Open, StringComparison.Ordinal))
            {
                foreach (var cost in participant.Progress?.Cost ?? [])
                {
                    lines.Add(CostLine($"{localizer.Get(LocKeys.BisCountOf, N(cost.Have), N(cost.Need))} {cost.Name}", cost.Missing, localizer, N));
                }
            }
        }

        return WithCost(lines, mine, itemId, localizer, N);
    }

    /// <summary>
    /// The short mark under a piece shown somewhere else than its own tooltip (a BiS target, an advisor step):
    /// whether it is a goal and of which teams (the operator, 2026-11-29). "Als Ziel gesetzt · auch Teamziel von
    /// Static A", "Teamziel von Static A", "Ziel erledigt", or <see langword="null"/> for no goal.
    /// </summary>
    /// <param name="mine">The goals last read, or <see langword="null"/>.</param>
    /// <param name="itemId">The piece.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <returns>The mark, or <see langword="null"/>.</returns>
    public static string? Mark(MyGoals? mine, long itemId, Localizer localizer)
    {
        if (mine is null || itemId <= 0)
        {
            return null;
        }

        // An own goal names the teams that set the item too (the server shows it once, on the own goal).
        if (mine.Goals.FirstOrDefault(g => g.Item?.Id == itemId) is { } goal)
        {
            if (goal.Done is not null)
            {
                return localizer.Get(LocKeys.GoalTooltipDone);
            }

            return goal.AlsoTeam.Count > 0
                ? localizer.Get(LocKeys.GoalMarkAlsoTeam, string.Join(", ", goal.AlsoTeam))
                : localizer.Get(LocKeys.GoalTooltipIsGoal);
        }

        var teams = mine.TeamGoals
            .Where(t => t.Item?.Id == itemId && !string.IsNullOrEmpty(t.Team?.Name))
            .Select(t => t.Team!.Name!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return teams.Count > 0 ? localizer.Get(LocKeys.GoalTeamOf, string.Join(", ", teams)) : null;
    }

    /// <summary>"Needed for: the wings", and what is held of it against what every open goal needs.</summary>
    private static List<GoalHintLine> WithCost(List<GoalHintLine> lines, MyGoals mine, long itemId, Localizer localizer, Func<long, string> n)
    {
        if (mine.Plan.FirstOrDefault(r => r.Id == itemId) is { } row)
        {
            var goals = row.Goals.Count > 0 ? string.Join(", ", row.Goals) : string.Empty;
            lines.Add(new GoalHintLine(localizer.Get(LocKeys.GoalTooltipNeededFor, goals), GoalHintTone.Plain));
            lines.Add(CostLine(localizer.Get(LocKeys.BisCountOf, n(row.Have), n(row.Need)), row.Missing, localizer, n));
        }

        return lines;
    }

    private static GoalHintLine CostLine(string counts, long missing, Localizer localizer, Func<long, string> n) =>
        missing > 0
            ? new GoalHintLine($"{counts}, {localizer.Get(missing == 1 ? LocKeys.GoalMissingOne : LocKeys.GoalMissing, n(missing))}", GoalHintTone.Missing)
            : new GoalHintLine($"{counts}, {localizer.Get(LocKeys.GoalEnough)}", GoalHintTone.Good);
}

/// <summary>
/// Where a goal's item comes from (<c>goals-source</c>): the server's line, shown only where nothing else says it
/// (agreed with the operator, 2026-11-29). Nothing when the server knows no way.
/// </summary>
public static class GoalSourceRules
{
    /// <summary>The line for an own goal: only without costs to show and when it is not held unused already.</summary>
    /// <param name="goal">The own goal.</param>
    /// <returns>The source, or <see langword="null"/> to show nothing.</returns>
    public static GoalSource? ForOwn(Goal goal) =>
        goal.Unused || goal.Progress is { Cost.Count: > 0 } ? null : Usable(goal.Source);

    /// <summary>The line for a goal of a team: only without costs and without the duty "Aus: …" names already.</summary>
    /// <param name="goal">The goal of the team.</param>
    /// <returns>The source, or <see langword="null"/> to show nothing.</returns>
    public static GoalSource? ForTeam(TeamGoal goal) =>
        goal.Way is { Cost.Count: > 0 } || goal.Where?.Duty is { Id: > 0 } ? null : Usable(goal.Source);

    private static GoalSource? Usable(GoalSource? source) => string.IsNullOrWhiteSpace(source?.Text) ? null : source;
}

/// <summary>Which item a goal named in the plan ("Was noch fehlt") is about.</summary>
public static class GoalPlanNames
{
    /// <summary>
    /// The item of the goal the plan names: an own goal by its item, a goal of a team as "item (team, team)", the
    /// way the server writes it. The plan carries names only.
    /// </summary>
    /// <param name="mine">The goals last read.</param>
    /// <param name="name">The name as the plan gives it.</param>
    /// <param name="itemName">The name shown for an item, from the server's name and the item id.</param>
    /// <returns>The item id, or 0 when no goal fits.</returns>
    public static long ItemId(MyGoals mine, string name, Func<string?, long, string> itemName)
    {
        var own = mine.Goals.Find(g => string.Equals(itemName(g.Item?.Name, g.Item?.Id ?? 0), name, StringComparison.Ordinal));
        if (own?.Item is { } item)
        {
            return item.Id;
        }

        return mine.TeamGoals.Find(NamesTeamGoal)?.Item?.Id ?? 0;

        bool NamesTeamGoal(TeamGoal goal)
        {
            // An item several teams want is named once, with all of them: "item (team, team)".
            var start = $"{itemName(goal.Item?.Name, goal.Item?.Id ?? 0)} (";
            return goal.Team?.Name is { Length: > 0 } team
                && name.StartsWith(start, StringComparison.Ordinal)
                && name.EndsWith(')')
                && name[start.Length..^1].Contains(team, StringComparison.Ordinal);
        }
    }
}

/// <summary>"Tauschbar gegen: …" for a goal on an exchange item (area <c>exchange</c>), from the server's <c>buys</c>.</summary>
public static class GoalBuysText
{
    /// <summary>The line, or <see langword="null"/> when the server named nothing the item buys.</summary>
    /// <param name="buys">The goal's <c>buys</c>.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <returns>The line, already translated.</returns>
    public static string? Line(GoalBuys? buys, Localizer localizer)
    {
        var names = buys?.Items
            .Select(i => i.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!)
            .ToList() ?? [];
        if (names.Count == 0)
        {
            return null;
        }

        var list = string.Join(", ", names);
        var more = buys!.Total - buys.Items.Count;
        if (more == 1)
        {
            list = localizer.Get(LocKeys.GoalBuysMoreOne, list);
        }
        else if (more > 1)
        {
            var culture = localizer.Language == Localizer.German ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.GetCultureInfo("en-US");
            list = localizer.Get(LocKeys.GoalBuysMore, list, more.ToString("N0", culture));
        }

        return localizer.Get(LocKeys.GoalBuys, list);
    }
}

/// <summary>The words for a character's state on a goal of the team, shared by the windows and the tooltip.</summary>
public static class TeamGoalText
{
    /// <summary>The state as the player reads it, and its colour.</summary>
    /// <param name="participant">The character or placeholder.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <returns>The words; "Offen" for an unknown state.</returns>
    public static (string Text, GoalHintTone Tone) State(TeamGoalParticipant participant, Localizer localizer) => participant.State switch
    {
        TeamGoalStates.Learned => (localizer.Get(LocKeys.GoalDoneLearned), GoalHintTone.Good),
        TeamGoalStates.Held => (localizer.Get(LocKeys.GoalDoneHeld), GoalHintTone.Good),
        TeamGoalStates.Have => (localizer.Get(LocKeys.TeamGoalStateHave), GoalHintTone.Good),
        TeamGoalStates.NoInterest => (localizer.Get(LocKeys.TeamGoalStateNoInterest), GoalHintTone.Plain),
        _ => (localizer.Get(LocKeys.TeamGoalStateOpen), GoalHintTone.Missing),
    };

    /// <summary>"gesetzt von Anna", or <see langword="null"/> without an answer.</summary>
    /// <param name="participant">The character or placeholder.</param>
    /// <param name="localizer">UI string resolver.</param>
    /// <returns>The words, or <see langword="null"/>.</returns>
    public static string? MarkedBy(TeamGoalParticipant participant, Localizer localizer) =>
        participant.Mark is { Mark: not null, By: { Length: > 0 } by } ? localizer.Get(LocKeys.TeamGoalMarkedBy, by) : null;
}
