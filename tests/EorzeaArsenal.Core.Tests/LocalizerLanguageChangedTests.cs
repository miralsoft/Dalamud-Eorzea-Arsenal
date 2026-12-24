using EorzeaArsenal.Localization;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>The localizer tells its host when the catalogue changes, so the interface library can follow.</summary>
public sealed class LocalizerLanguageChangedTests
{
    [Fact]
    public void Only_a_change_to_another_catalogue_is_reported()
    {
        var localizer = new Localizer(Localizer.English);
        var raised = 0;
        localizer.LanguageChanged += () => raised++;

        localizer.Language = Localizer.English;
        Assert.Equal(0, raised);

        localizer.Language = Localizer.German;
        Assert.Equal(1, raised);

        // An unknown code falls back to English, which is a change from German.
        localizer.Language = "xx";
        Assert.Equal(Localizer.English, localizer.Language);
        Assert.Equal(2, raised);

        localizer.Language = "xx";
        Assert.Equal(2, raised);
    }
}
