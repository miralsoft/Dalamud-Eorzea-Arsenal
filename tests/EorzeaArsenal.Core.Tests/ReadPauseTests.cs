using EorzeaArsenal.Abstractions;
using EorzeaArsenal.Core;
using EorzeaArsenal.Model;
using EorzeaArsenal.Tests.TestSupport;
using Xunit;

namespace EorzeaArsenal.Tests;

public sealed class ReadPauseTests
{
    private static ApiError Error(ApiErrorKind kind, TimeSpan? retryAfter = null) => new() { Kind = kind, Message = "x", RetryAfter = retryAfter };

    [Fact]
    public void AFailureHoldsOnlyWhatFailed()
    {
        var clock = new TestClock();
        var pause = new ReadPause(clock);
        pause.Failed("a", Error(ApiErrorKind.Network));

        Assert.True(pause.Holds("a"));
        Assert.False(pause.Holds("b"));
        clock.Advance(ReadPause.AfterFailure);
        Assert.False(pause.Holds("a"));
    }

    [Fact]
    public void ARateLimitHoldsEverythingAsLongAsTheServerSays()
    {
        var clock = new TestClock();
        var pause = new ReadPause(clock);
        pause.Failed("a", Error(ApiErrorKind.RateLimited, TimeSpan.FromMinutes(3)));

        // A press on "refresh" does not lift it.
        pause.Clear();
        Assert.True(pause.Holds("b"));
        clock.Advance(TimeSpan.FromMinutes(3));
        Assert.False(pause.Holds("b"));
    }

    [Fact]
    public void ARefusalWaitsLongerAndClearLiftsIt()
    {
        var clock = new TestClock();
        var pause = new ReadPause(clock);
        pause.Failed("a", Error(ApiErrorKind.Forbidden));

        clock.Advance(ReadPause.AfterFailure);
        Assert.True(pause.Holds("a"));
        pause.Clear();
        Assert.False(pause.Holds("a"));
    }

    [Fact]
    public async Task HoldingsAreNotAskedAgainRightAfterAFailure()
    {
        var clock = new TestClock();
        var api = new FakeApiClient { HoldingsResult = ApiResult<HoldingsResponse>.Fail(Error(ApiErrorKind.Network)) };
        var tokens = new InMemoryTokenStore();
        tokens.SetApiKey("key");
        var service = new HoldingsService(api, tokens, NullLog.Instance, clock: clock);

        await service.PrefetchAsync([10L], CancellationToken.None);
        await service.PrefetchAsync([10L], CancellationToken.None);
        Assert.Single(api.HoldingsRequests);

        clock.Advance(ReadPause.AfterFailure);
        await service.PrefetchAsync([10L], CancellationToken.None);
        Assert.Equal(2, api.HoldingsRequests.Count);
    }

    [Fact]
    public async Task ARateLimitStopsTheRemainingChunks()
    {
        var api = new FakeApiClient { HoldingsResult = ApiResult<HoldingsResponse>.Fail(Error(ApiErrorKind.RateLimited)) };
        var tokens = new InMemoryTokenStore();
        tokens.SetApiKey("key");
        var service = new HoldingsService(api, tokens, NullLog.Instance, clock: new TestClock());

        await service.PrefetchAsync(Enumerable.Range(1, 150).Select(i => (long)i), CancellationToken.None);
        Assert.Single(api.HoldingsRequests);
    }
}
