namespace EorzeaArsenal.Core;

/// <summary>Rules of the "how to get it" steps that do not depend on how they are drawn.</summary>
public static class SourcingRules
{
    /// <summary>
    /// Whether every count of a step is covered: what is held reaches what is needed for each one. A step with
    /// several costs is done only then, never by its first cost alone.
    /// </summary>
    /// <param name="counts">Each cost's held and needed number.</param>
    /// <returns><see langword="true"/> when there is at least one count and none is short.</returns>
    public static bool AllCovered(IEnumerable<(int Have, int Need)> counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        var any = false;
        foreach (var (have, need) in counts)
        {
            any = true;
            if (have < need)
            {
                return false;
            }
        }

        return any;
    }
}
