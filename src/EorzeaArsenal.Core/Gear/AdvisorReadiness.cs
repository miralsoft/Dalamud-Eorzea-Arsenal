using EorzeaArsenal.Model;

namespace EorzeaArsenal.Gear;

/// <summary>What a purchase-advisor step is still waiting for before it can be done.</summary>
public enum AdvisorWait
{
    /// <summary>Nothing: everything the step needs is there, it can be done now.</summary>
    None,

    /// <summary>Capped weeks of tomestones still to save (<see cref="AdvisorWhen.Week"/>).</summary>
    Weeks,

    /// <summary>Raid books still to collect (<see cref="AdvisorWhen.Books"/>).</summary>
    Books,

    /// <summary>A material the step consumes is not held in the number it needs.</summary>
    Material,
}

/// <summary>
/// Whether a purchase-advisor step is ready, honestly: only when the tomestones, the books <b>and</b> every
/// material it consumes are there.
/// </summary>
/// <remarks>
/// The server's <see cref="AdvisorStep.When"/> schedules tomestones and books, the two things that come in
/// weekly. A material such as an upgrade glaze is not scheduled there, so a step could read "now" with a
/// check mark while the line under it said the glaze was missing (the in-game review of 2.0). The counts are
/// the higher of the server's (it alone covers retainers) and the live in-game one (a stack picked up since
/// the last sync), the same rule as everywhere else in the advisor.
/// </remarks>
public static class AdvisorReadiness
{
    /// <summary>What the step is waiting for; <see cref="AdvisorWait.None"/> when it can be done now.</summary>
    /// <param name="step">The step as the server ranked it.</param>
    /// <param name="ownedNow">The live in-game count per item id, or <see langword="null"/> for none.</param>
    /// <returns>The first thing missing: weeks, then books, then a material.</returns>
    public static AdvisorWait Of(AdvisorStep step, Func<long, int>? ownedNow = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        if (step.When is { Week: > 0 })
        {
            return AdvisorWait.Weeks;
        }

        if (step.When is { Books: > 0 })
        {
            return AdvisorWait.Books;
        }

        foreach (var material in step.Material ?? [])
        {
            if (Held(material, ownedNow) < material.Count)
            {
                return AdvisorWait.Material;
            }
        }

        return AdvisorWait.None;
    }

    /// <summary>How many of a step's material are held: the higher of the server count and the live one.</summary>
    /// <param name="material">The material with the server's count.</param>
    /// <param name="ownedNow">The live in-game count per item id, or <see langword="null"/> for none.</param>
    /// <returns>The count to judge the material by.</returns>
    public static int Held(AdvisorMaterial material, Func<long, int>? ownedNow = null)
    {
        ArgumentNullException.ThrowIfNull(material);
        return Math.Max(material.Owned, ownedNow?.Invoke(material.Id) ?? 0);
    }
}
