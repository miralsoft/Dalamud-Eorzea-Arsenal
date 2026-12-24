using System.Collections.Concurrent;
using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Model;

namespace EorzeaArsenal.Core;

/// <summary>
/// How long a read that failed is left alone before it is asked again (R23). The pages ask for what they show on
/// every frame, so without a pause a failed read was repeated the moment it ended: offline, refused, or while the
/// server was already saying "too many requests".
/// </summary>
/// <remarks>
/// A rate limit holds every read of the service, because it is the key that is limited and not the item asked for;
/// any other failure holds only what failed. Safe to use from any thread.
/// </remarks>
public sealed class ReadPause
{
    /// <summary>The pause after an ordinary failure (offline, a server error).</summary>
    public static readonly TimeSpan AfterFailure = TimeSpan.FromSeconds(30);

    /// <summary>The pause after a rate limit that names no time of its own.</summary>
    public static readonly TimeSpan AfterRateLimit = TimeSpan.FromSeconds(60);

    /// <summary>The pause after a refusal, which asking again does not change by itself.</summary>
    public static readonly TimeSpan AfterRefusal = TimeSpan.FromMinutes(5);

    private readonly IClock _clock;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _until = new(StringComparer.Ordinal);
    private long _allUntilTicks;

    /// <summary>Creates the pause.</summary>
    /// <param name="clock">The clock; null for the real one.</param>
    public ReadPause(IClock? clock = null) => _clock = clock ?? new SystemClock();

    /// <summary>Whether a rate limit holds every read.</summary>
    public bool HoldsAll => _clock.UtcNow.UtcTicks < Interlocked.Read(ref _allUntilTicks);

    /// <summary>Whether a read is to wait.</summary>
    /// <param name="key">What is read.</param>
    /// <returns><see langword="true"/> while it is left alone.</returns>
    public bool Holds(string key) => HoldsAll || (_until.TryGetValue(key, out var until) && _clock.UtcNow < until);

    /// <summary>Notes a failed read.</summary>
    /// <param name="key">What was read.</param>
    /// <param name="error">What the server answered; null when the read threw.</param>
    public void Failed(string key, ApiError? error)
    {
        var now = _clock.UtcNow;
        if (error?.Kind == ApiErrorKind.RateLimited)
        {
            Interlocked.Exchange(ref _allUntilTicks, (now + (error.RetryAfter ?? AfterRateLimit)).UtcTicks);
            return;
        }

        _until[key] = now + (error?.Kind is ApiErrorKind.Forbidden or ApiErrorKind.Unauthorized ? AfterRefusal : AfterFailure);
    }

    /// <summary>Lets everything be asked again, as a press on "refresh" does. A rate limit stays in force.</summary>
    public void Clear() => _until.Clear();
}
