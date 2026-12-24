using System.Text;
using System.Text.RegularExpressions;

namespace EorzeaArsenal.Core;

/// <summary>
/// The technical details of an error as the report window prefills them (ArsenalUI's error page, "Problem melden"):
/// the type and message, then the stack, each inner exception after it. File paths are cut to the file name, so a
/// Windows user name in a path (C:\Users\name\...) never leaves the machine. Kept short enough to leave room for the
/// player's own words.
/// </summary>
public static partial class ErrorReportText
{
    /// <summary>The most characters the details take, well under the report's limit.</summary>
    public const int MaxLength = 2000;

    /// <summary>Writes the details of an error for a report.</summary>
    /// <param name="error">What was thrown.</param>
    /// <returns>Type, message and stack, paths cut to file names, at most <see cref="MaxLength"/> characters.</returns>
    public static string For(Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var text = new StringBuilder();
        for (var current = error; current is not null; current = current.InnerException)
        {
            if (current != error)
            {
                text.Append("--- inner: ");
            }

            text.Append(current.GetType().Name).Append(": ").AppendLine(CutMessagePaths(current.Message));
            if (!string.IsNullOrEmpty(current.StackTrace))
            {
                text.AppendLine(CutPaths(current.StackTrace));
            }
        }

        var result = text.ToString().TrimEnd();
        return result.Length <= MaxLength ? result : string.Concat(result.AsSpan(0, MaxLength - 1), "…");
    }

    /// <summary>"in C:\any\folder\File.cs:line 12" becomes "in File.cs:line 12"; the same for forward slashes.</summary>
    /// <param name="stack">A stack trace.</param>
    /// <returns>The stack with every path cut to its file name.</returns>
    public static string CutPaths(string stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        return PathPattern().Replace(stack, m => m.Groups["file"].Value);
    }

    /// <summary>
    /// A message with the folders of every path in it taken out: "Could not find file 'C:\Users\name\x.json'"
    /// becomes "Could not find file 'x.json'". A path that ends at the user's own folder names nobody either.
    /// </summary>
    /// <param name="message">An exception's message.</param>
    /// <returns>The message without folders.</returns>
    public static string CutMessagePaths(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return AnyPathPattern().Replace(UserFolderPattern().Replace(message, "user"), m => m.Groups["file"].Value);
    }

    [GeneratedRegex(@"(?<=[\\/](?:Users|home)[\\/])(?:[^\\/:*?""<>|\r\n]+(?=[\\/])|[^\\/:*?""<>|\r\n']+)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex UserFolderPattern();

    [GeneratedRegex(@"(?:(?<![A-Za-z])[A-Za-z]:[\\/]|\\\\|(?<![\w/:.])/(?=[^\\/:*?""<>|\r\n]+/))(?:[^\\/:*?""<>|\r\n]+[\\/])*(?<file>[^\\/:*?""<>|\r\n']*)", RegexOptions.CultureInvariant)]
    private static partial Regex AnyPathPattern();

    [GeneratedRegex(@"(?:[A-Za-z]:)?[\\/](?:[^\\/:*?""<>|\r\n]+[\\/])*(?<file>[^\\/:*?""<>|\r\n]+\.cs)", RegexOptions.CultureInvariant)]
    private static partial Regex PathPattern();
}
