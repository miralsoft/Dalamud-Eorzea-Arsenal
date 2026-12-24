using EorzeaArsenal.Core;
using Xunit;

namespace EorzeaArsenal.Tests;

public sealed class ErrorReportTextTests
{
    [Fact]
    public void PathsAreCutToTheFileName()
    {
        var stack = "   at A.B.C() in C:\\Users\\Someone\\Documents\\Repo\\src\\Page.cs:line 324\n"
            + "   at D.E() in /home/someone/repo/Shell.cs:line 48";
        var cut = ErrorReportText.CutPaths(stack);
        Assert.Contains("in Page.cs:line 324", cut, StringComparison.Ordinal);
        Assert.Contains("in Shell.cs:line 48", cut, StringComparison.Ordinal);
        Assert.DoesNotContain("Someone", cut, StringComparison.Ordinal);
        Assert.DoesNotContain("someone", cut, StringComparison.Ordinal);
    }

    [Fact]
    public void TypeMessageAndInnerErrorsAreWritten()
    {
        Exception thrown;
        try
        {
            try
            {
                throw new ArgumentException("inner problem");
            }
            catch (ArgumentException inner)
            {
                throw new InvalidOperationException("outer problem", inner);
            }
        }
        catch (InvalidOperationException e)
        {
            thrown = e;
        }

        var text = ErrorReportText.For(thrown);
        Assert.StartsWith("InvalidOperationException: outer problem", text, StringComparison.Ordinal);
        Assert.Contains("--- inner: ArgumentException: inner problem", text, StringComparison.Ordinal);
        Assert.Contains("TypeMessageAndInnerErrorsAreWritten", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Could not find file 'C:\\Users\\Some One\\AppData\\Roaming\\x.json'.", "Could not find file 'x.json'.")]
    [InlineData("Access to the path 'C:\\Users\\Someone' is denied.", "Access to the path 'user' is denied.")]
    [InlineData("Could not find 'C:\\Users\\O'Someone\\a\\x.json'.", "Could not find 'x.json'.")]
    [InlineData("No access to \\\\server\\Someone\\x.json", "No access to x.json")]
    [InlineData("Could not open /home/someone/.xlcore/x.json", "Could not open x.json")]
    [InlineData("Ratio 3/4, see https://xivarsenal.app/hilfe/plugin", "Ratio 3/4, see https://xivarsenal.app/hilfe/plugin")]
    public void AMessageNamesNoFolders(string message, string expected)
    {
        Assert.Equal(expected, ErrorReportText.CutMessagePaths(message));
        Assert.DoesNotContain("omeone", ErrorReportText.For(new InvalidOperationException(message)), StringComparison.Ordinal);
    }

    [Fact]
    public void LongDetailsAreCut()
    {
        var text = ErrorReportText.For(new InvalidOperationException(new string('x', 5000)));
        Assert.Equal(ErrorReportText.MaxLength, text.Length);
    }
}
