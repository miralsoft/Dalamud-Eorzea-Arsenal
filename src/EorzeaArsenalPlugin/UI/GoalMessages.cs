using System.Globalization;
using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Plugin.UI;

/// <summary>The player's sentence for a goal that could not be added or removed, from the contract's answers.</summary>
internal static class GoalMessages
{
    /// <summary>Describes a failed add or remove.</summary>
    /// <param name="localizer">UI string resolver.</param>
    /// <param name="error">The error.</param>
    /// <param name="name">The item's name.</param>
    /// <returns>The sentence.</returns>
    public static string Describe(Localizer localizer, ApiError error, string name) => error.Kind switch
    {
        ApiErrorKind.Conflict => localizer.Get(LocKeys.GoalConflict, name),
        ApiErrorKind.BadRequest => localizer.Get(LocKeys.GoalUnknownItem, name),
        ApiErrorKind.NotFound => localizer.Get(LocKeys.GoalNeedsSync),
        ApiErrorKind.RateLimited => localizer.Get(LocKeys.GoalBusy),
        _ => localizer.Get(LocKeys.GoalFailed, error.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? error.Kind.ToString()),
    };
}
