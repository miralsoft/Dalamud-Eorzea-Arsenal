using EorzeaArsenal.Core;
using EorzeaArsenal.Model;
using Xunit;

namespace EorzeaArsenal.Tests;

public sealed class WaitingJumpTests
{
    private readonly Dictionary<long, WaitingCounts> _counts = new()
    {
        [2] = new WaitingCounts { Members = 1, Total = 1 },
        [3] = new WaitingCounts { Zeiten = 2, Termine = 1, Total = 3 },
    };

    private (long, WaitingTab)? Pick(IReadOnlyList<long> ids, bool times = true, bool lineup = true) =>
        WaitingJump.Pick(ids, id => _counts.GetValueOrDefault(id), times, _ => lineup);

    [Fact]
    public void TheFirstTeamInTheSelectorWithSomethingWaitingWins()
    {
        Assert.Equal((2L, WaitingTab.Lineup), Pick([1, 2, 3]));
        Assert.Equal((3L, WaitingTab.Events), Pick([3, 2]));
    }

    [Fact]
    public void EventsComeBeforePollsAndPollsBeforeJoinRequests()
    {
        Assert.Equal(WaitingTab.Events, Pick([3])!.Value.Item2);
        _counts[4] = new WaitingCounts { Zeiten = 1, Members = 1, Total = 2 };
        Assert.Equal(WaitingTab.Times, Pick([4])!.Value.Item2);
    }

    [Fact]
    public void ATabTheTeamDoesNotOfferIsSkipped()
    {
        Assert.Null(Pick([2], lineup: false));
        _counts[5] = new WaitingCounts { Zeiten = 1, Total = 1 };
        Assert.Null(Pick([5], times: false));
    }

    [Fact]
    public void NothingWaitingLeadsNowhere() => Assert.Null(Pick([1, 9]));
}
