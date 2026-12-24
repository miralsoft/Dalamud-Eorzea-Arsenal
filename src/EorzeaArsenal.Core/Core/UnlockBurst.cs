using System.Globalization;

namespace EorzeaArsenal.Core;

/// <summary>
/// Gathers what the game reports as unlocked until it is quiet for a moment. At a login after a game start Dalamud
/// reports everything the character ever unlocked, thousands within one frame; together they are one line in the log
/// and one send.
/// </summary>
public sealed class UnlockBurst
{
    /// <summary>How long nothing more may arrive before the reports are handed out, in milliseconds.</summary>
    public const long QuietMilliseconds = 500;

    private readonly Lock _gate = new();
    private readonly SortedDictionary<string, int> _counts = new(StringComparer.Ordinal);
    private long _last;

    /// <summary>Notes one report.</summary>
    /// <param name="kind">The collection's kind it belongs to, one of <c>UnlockKinds</c>.</param>
    /// <param name="now">The time in milliseconds, from any steady clock.</param>
    public void Note(string kind, long now)
    {
        lock (_gate)
        {
            _counts[kind] = _counts.GetValueOrDefault(kind) + 1;
            _last = now;
        }
    }

    /// <summary>Hands out everything noted once it has been quiet, and starts anew.</summary>
    /// <param name="now">The time in milliseconds, from the same clock as <see cref="Note"/>.</param>
    /// <returns>What was reported, for the log ("267 card, 1 mount"), or <see langword="null"/> while there is nothing to hand out.</returns>
    public string? Take(long now)
    {
        lock (_gate)
        {
            if (_counts.Count == 0 || now - _last < QuietMilliseconds)
            {
                return null;
            }

            var summary = string.Join(", ", _counts.Select(kv => string.Create(CultureInfo.InvariantCulture, $"{kv.Value} {kv.Key}")));
            _counts.Clear();
            return summary;
        }
    }
}
