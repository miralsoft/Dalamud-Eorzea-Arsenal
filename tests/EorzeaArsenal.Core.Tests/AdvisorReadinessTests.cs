using EorzeaArsenal.Gear;
using EorzeaArsenal.Model;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>
/// A step is ready only when everything it needs is there. The server's "when" covers tomestones and
/// books; a material it consumes is the plugin's to check, or a step reads "now" with a missing glaze
/// right under it.
/// </summary>
public sealed class AdvisorReadinessTests
{
    private const long Glaze = 46246;

    private static AdvisorStep Step(AdvisorWhen? when, params AdvisorMaterial[] material) => new()
    {
        Slot = "Body",
        To = 1,
        Kind = "augment",
        When = when,
        Material = [.. material],
    };

    private static AdvisorMaterial Material(int count, int owned) => new() { Id = Glaze, Count = count, Owned = owned };

    [Fact]
    public void AStepWithEverythingHeldIsReady()
    {
        var step = Step(new AdvisorWhen { Now = true }, Material(count: 1, owned: 1));

        Assert.Equal(AdvisorWait.None, AdvisorReadiness.Of(step));
    }

    [Fact]
    public void AMissingMaterialIsNotNowEvenWhenTheServerSaysNow()
    {
        var step = Step(new AdvisorWhen { Now = true }, Material(count: 1, owned: 0));

        Assert.Equal(AdvisorWait.Material, AdvisorReadiness.Of(step));
    }

    [Fact]
    public void TheLiveCountBeatsAStaleServerCount()
    {
        var step = Step(new AdvisorWhen { Now = true }, Material(count: 2, owned: 0));

        Assert.Equal(AdvisorWait.None, AdvisorReadiness.Of(step, id => id == Glaze ? 2 : 0));
        Assert.Equal(2, AdvisorReadiness.Held(step.Material![0], id => id == Glaze ? 2 : 0));
    }

    [Fact]
    public void ALowerLiveCountNeverHidesWhatTheServerCounted()
    {
        // The retainers are only in the server's count; the bags saying 0 does not empty them.
        var step = Step(new AdvisorWhen { Now = true }, Material(count: 1, owned: 3));

        Assert.Equal(AdvisorWait.None, AdvisorReadiness.Of(step, _ => 0));
    }

    [Fact]
    public void WeeksAndBooksComeBeforeTheMaterial()
    {
        Assert.Equal(AdvisorWait.Weeks, AdvisorReadiness.Of(Step(new AdvisorWhen { Week = 2 }, Material(1, 0))));
        Assert.Equal(AdvisorWait.Books, AdvisorReadiness.Of(Step(new AdvisorWhen { Books = 1 }, Material(1, 0))));
    }

    [Fact]
    public void AStepWithoutWhenOrMaterialIsReady()
    {
        Assert.Equal(AdvisorWait.None, AdvisorReadiness.Of(Step(when: null)));
    }
}
