using EorzeaArsenal.Core;
using EorzeaArsenal.Model;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>What the game reports as unlocked at a login: thousands in one frame, one line and one send.</summary>
public sealed class UnlockBurstTests
{
    [Fact]
    public void NothingNoted_HandsOutNothing() => Assert.Null(new UnlockBurst().Take(10_000));

    [Fact]
    public void ReportsOfALogin_AreHandedOutOnceAndTogether()
    {
        var burst = new UnlockBurst();
        for (var i = 0; i < 20_000; i++)
        {
            burst.Note(i % 2 == 0 ? UnlockKinds.Mount : UnlockKinds.Card, 1_000);
        }

        Assert.Equal("10000 card, 10000 mount", burst.Take(1_000 + UnlockBurst.QuietMilliseconds));
        Assert.Null(burst.Take(60_000));
    }

    [Fact]
    public void WhileMoreArrives_ItWaits()
    {
        var burst = new UnlockBurst();
        burst.Note(UnlockKinds.Mount, 1_000);
        Assert.Null(burst.Take(1_000 + UnlockBurst.QuietMilliseconds - 1));
        burst.Note(UnlockKinds.Mount, 1_400);
        Assert.Null(burst.Take(1_000 + UnlockBurst.QuietMilliseconds));
        Assert.Equal("2 mount", burst.Take(1_400 + UnlockBurst.QuietMilliseconds));
    }

    [Fact]
    public void ALaterUnlock_IsHandedOutOnItsOwn()
    {
        var burst = new UnlockBurst();
        burst.Note(UnlockKinds.Card, 0);
        Assert.Equal("1 card", burst.Take(5_000));
        burst.Note(UnlockKinds.Minion, 6_000);
        Assert.Equal("1 minion", burst.Take(7_000));
    }
}
