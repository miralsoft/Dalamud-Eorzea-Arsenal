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

    [Fact]
    public void LongDetailsAreCut()
    {
        var text = ErrorReportText.For(new InvalidOperationException(new string('x', 5000)));
        Assert.Equal(ErrorReportText.MaxLength, text.Length);
    }
}
