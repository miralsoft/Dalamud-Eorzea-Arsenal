using EorzeaArsenal.Core;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>
/// The pure rules behind the Teams tabs: a mechanic's kind. A sourcing step's tick is ArsenalUI's since 1.3.0,
/// which ticks a step with several counts only once every count is covered.
/// </summary>
public sealed class TeamsUiRulesTests
{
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
