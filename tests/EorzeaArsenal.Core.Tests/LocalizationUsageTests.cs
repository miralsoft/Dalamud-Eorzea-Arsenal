using System.Reflection;
using System.Text.RegularExpressions;
using EorzeaArsenal.Localization;
using Xunit;

namespace EorzeaArsenal.Tests;

/// <summary>
/// Every text key is used by some code (foundation, plugin blueprint section 6). A text whose control was
/// removed stays in both catalogues, is translated and kept for nothing, and no other check notices; the move
/// onto ArsenalUI left fifty-two of them behind.
/// </summary>
public sealed partial class LocalizationUsageTests
{
    [Fact]
    public void EveryKeyIsUsedOutsideTheCatalogues()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file);
            if (name is "Localizer.cs" or "LocKeys.cs" ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match match in KeyReference().Matches(File.ReadAllText(file)))
            {
                used.Add(match.Groups[1].Value);
            }
        }

        var unused = typeof(LocKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => f.Name)
            .Where(n => !used.Contains(n))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(unused.Count == 0, $"Text keys no code uses: {string.Join(", ", unused)}");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CHANGELOG.md")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    [GeneratedRegex(@"LocKeys\.([A-Za-z0-9]+)")]
    private static partial Regex KeyReference();
}
