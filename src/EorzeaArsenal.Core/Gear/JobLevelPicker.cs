namespace EorzeaArsenal.Gear;

/// <summary>One row of the game's <c>ClassJob</c> sheet, as far as the job levels need it.</summary>
/// <param name="Abbreviation">The three letters, e.g. <c>PLD</c> or <c>GLA</c>.</param>
/// <param name="ExpArrayIndex">Where the level is held; -1 for none. A class and its job share it.</param>
/// <param name="JobIndex">0 for a class (and for a crafter or gatherer), above 0 for a job.</param>
public readonly record struct ClassJobRow(string Abbreviation, int ExpArrayIndex, int JobIndex);

/// <summary>
/// Picks which rows of the <c>ClassJob</c> sheet the achievement report names: every job, and every class
/// that has no job of its own (the crafters and gatherers). A class whose level a job shares is left out, so
/// the report says <c>PLD</c>, not <c>GLA</c>, as the contract asks; both jobs of the arcanist are kept.
/// </summary>
public static class JobLevelPicker
{
    /// <summary>The rows to report, each with where its level is held.</summary>
    /// <param name="rows">The sheet's rows.</param>
    /// <returns>The abbreviation (upper case) and level index of each row to report.</returns>
    public static IReadOnlyList<(string Abbreviation, int ExpArrayIndex)> Pick(IEnumerable<ClassJobRow> rows)
    {
        var usable = rows
            .Where(row => row.ExpArrayIndex >= 0 && row.Abbreviation is { Length: 3 })
            .ToList();
        var sharedWithAJob = usable
            .Where(row => row.JobIndex > 0)
            .Select(row => row.ExpArrayIndex)
            .ToHashSet();

        return [.. usable
            .Where(row => row.JobIndex > 0 || !sharedWithAJob.Contains(row.ExpArrayIndex))
            .Select(row => (row.Abbreviation.ToUpperInvariant(), row.ExpArrayIndex))
            .DistinctBy(pick => pick.Item1)];
    }
}
