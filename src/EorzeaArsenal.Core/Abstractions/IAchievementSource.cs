using EorzeaArsenal.Model;

namespace EorzeaArsenal.Abstractions;

/// <summary>What the game holds of a character's achievements and job levels at one moment.</summary>
/// <param name="Character">The logged-in character.</param>
/// <param name="ListLoaded">
/// Whether the game holds the full list of earned achievements. It loads it only when the achievement window
/// is opened; before that <paramref name="Completed"/> is empty and means nothing.
/// </param>
/// <param name="Completed">Every earned achievement id, when <paramref name="ListLoaded"/>; else empty.</param>
/// <param name="Recent">The last achievements the game saw earned (up to five), held without the full list.</param>
/// <param name="Levels">The level per job abbreviation, only jobs above level 0.</param>
public sealed record AchievementSnapshot(
    CharacterDto Character,
    bool ListLoaded,
    IReadOnlyCollection<int> Completed,
    IReadOnlyList<int> Recent,
    IReadOnlyDictionary<string, int> Levels);

/// <summary>
/// Reads the earned achievements and the job levels. The concrete implementation lives in the plugin and reads
/// the game on the framework thread (P1); tests use a fake. It never asks the game server for the list.
/// </summary>
public interface IAchievementSource
{
    /// <summary>Whether a character is logged in and can be read (P4).</summary>
    bool IsAvailable { get; }

    /// <summary>Reads what the game holds right now.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The snapshot, or <see langword="null"/> when nothing can be read. Never throws (P2).</returns>
    Task<AchievementSnapshot?> ReadAsync(CancellationToken ct);
}

/// <summary>What this machine remembers of one character's achievement reports, kept in the plugin config.</summary>
public sealed class AchievementRecord
{
    /// <summary>The UTC day of the last report of the full list, <c>YYYY-MM-DD</c>; empty when never.</summary>
    public string FullDay { get; set; } = string.Empty;

    /// <summary>The UTC day of the last report of any kind, <c>YYYY-MM-DD</c>; empty when never.</summary>
    public string Day { get; set; } = string.Empty;

    /// <summary>The achievement ids the server took from this machine, ascending.</summary>
    public List<int> Sent { get; set; } = [];

    /// <summary>The levels as last taken, <c>PLD:100,WHM:92</c>; a difference is a level-up to report.</summary>
    public string Levels { get; set; } = string.Empty;

    /// <summary>
    /// When the server last answered with ids it does not know (round-trip UTC); everything sent goes again an hour
    /// later. Empty when it knew all of them; <see langword="null"/> for a record from before this was kept, which
    /// sends everything once more.
    /// </summary>
    public string? UnknownAt { get; set; }
}
