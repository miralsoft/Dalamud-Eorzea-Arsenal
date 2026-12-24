using EorzeaArsenal.Core;
using EorzeaArsenal.Localization;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>The short count lines of the Teams page: zero parts stay away, singular and plural are pairs.</summary>
public sealed class CountsTextTests
{
    private static readonly Localizer De = new(Localizer.German);
    private static readonly Localizer En = new(Localizer.English);

    [Fact]
    public void AnswersLeaveOutTheZeroParts()
    {
        Assert.Equal("Ja 5", CountsText.Answers(5, 0, 0, 0, De));
        Assert.Equal("Ja 3 · Nein 1 · Offen 2", CountsText.Answers(3, 0, 1, 2, De));
        Assert.Equal("Yes 1 · Maybe 2 · No 3 · Open 4", CountsText.Answers(1, 2, 3, 4, En));
    }

    [Fact]
    public void NoAnswerAtAllSaysNothing() => Assert.Null(CountsText.Answers(0, 0, 0, 0, De));

    [Fact]
    public void TheCoreAtTheStartCountsTheSilentRest()
    {
        var line = CountsText.AtStart(new HalfHourCounts(Can: 3, Maybe: 0, Unclear: 1, Cannot: 0, Size: 5), De);

        Assert.Equal("3 können, 1 Woche offen, 1 ohne Angabe", line);
    }

    [Fact]
    public void TheCoreAtTheStartUsesTheSingular()
    {
        var line = CountsText.AtStart(new HalfHourCounts(Can: 1, Maybe: 1, Unclear: 0, Cannot: 1, Size: 3), De);

        Assert.Equal("1 kann, 1 wenn nötig, 1 kann nicht", line);
    }

    [Fact]
    public void AnEmptyGroupSaysNothing() => Assert.Null(CountsText.AtStart(new HalfHourCounts(0, 0, 0, 0, 0), De));

    [Fact]
    public void TheFarmLineNamesWhatIsLeft()
    {
        Assert.Equal("5 fehlen · 6 nur anlegen", CountsText.Farm(5, 6, De));
        Assert.Equal("1 fehlt", CountsText.Farm(1, 0, De));
        Assert.Equal("1 to put on", CountsText.Farm(0, 1, En));
        Assert.Null(CountsText.Farm(0, 0, De));
    }

    [Fact]
    public void HaveAgainstNeedReadsXOfYInTheReadersNumbers()
    {
        Assert.Equal("0 von 20.000", CountsText.Of(0, 20000, De));
        Assert.Equal("2 of 4", CountsText.Of(2, 4, En));
        Assert.Equal("1,200 of 20,000", CountsText.Of(1200, 20000, En));
    }

    [Fact]
    public void HaveIsCappedAtTheNeed()
    {
        Assert.Equal("825 von 825", CountsText.Of(1641, 825, De));
        Assert.Equal("0 von 3", CountsText.Of(-2, 3, De));
    }
}
