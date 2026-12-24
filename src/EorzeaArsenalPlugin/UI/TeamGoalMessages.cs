using System.Globalization;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>The player's sentence for a goal of the team that could not be set or answered, from the contract's answers.</summary>
internal static class TeamGoalMessages
{
    /// <summary>Describes a failed write on a goal of the team.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="error">The error.</param>
    /// <param name="name">The item's name.</param>
    /// <returns>The sentence.</returns>
    public static string Describe(Localizer localizer, ApiError? error, string name) => error?.Kind switch
    {
        ApiErrorKind.Forbidden => localizer.Get(LocKeys.TeamGoalForbidden),
        ApiErrorKind.Conflict => localizer.Get(LocKeys.TeamGoalConflict),
        ApiErrorKind.BadRequest or ApiErrorKind.Validation => localizer.Get(LocKeys.TeamGoalUnknown, name),
        ApiErrorKind.NotFound => localizer.Get(LocKeys.TeamGoalNotFound),
        ApiErrorKind.RateLimited => localizer.Get(LocKeys.GoalBusy),
        _ => localizer.Get(LocKeys.TeamGoalFailed, error?.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? error?.Kind.ToString() ?? "?"),
    };
}
