using EorzeaArsenal.Core;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>The pure rules behind the Teams tabs on ArsenalUI 1.2.0: a sourcing step's tick and a mechanic's kind.</summary>
public sealed class TeamsUiRulesTests
{
    [Fact]
    public void AStepIsDoneOnlyWhenEveryCountIsCovered()
    {
        Assert.True(SourcingRules.AllCovered([(3, 3), (900, 495)]));
        Assert.False(SourcingRules.AllCovered([(3, 3), (100, 495)]));
        Assert.False(SourcingRules.AllCovered([(0, 1)]));
    }

    [Fact]
    public void AStepWithoutCountsIsNotDoneByTheRule() => Assert.False(SourcingRules.AllCovered([]));

    [Theory]
    [InlineData("raidwide", MitTagKind.Raidwide)]
    [InlineData("Raid-wide", MitTagKind.Raidwide)]
    [InlineData("tankbuster", MitTagKind.Tankbuster)]
    [InlineData("Tank Buster", MitTagKind.Tankbuster)]
    [InlineData("spread", MitTagKind.Other)]
    [InlineData("", MitTagKind.Other)]
    [InlineData(null, MitTagKind.Other)]
    public void AMechanicsTagNamesItsKind(string? tag, MitTagKind kind) => Assert.Equal(kind, MitTags.Of(tag));
}
