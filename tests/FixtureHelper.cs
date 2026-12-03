namespace Trysac.LlmFinops.Tests;

/// <summary>Helper utilities for locating test fixtures and creating isolated temporary fixture directories.</summary>
public static class FixtureHelper
{
    /// <summary>Resolves the path to a file inside <c>tests/fixtures</c>.</summary>
    /// <param name="relativePath">Relative path under <c>tests/fixtures</c>.</param>
    /// <returns>Full path to the fixture file.</returns>
    public static string GetFixturePath(string relativePath)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        var candidates = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
        foreach (var start in candidates)
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "tests", "fixtures", relativePath);
                if (File.Exists(candidate) || Directory.Exists(candidate))
                {
                    return candidate;
                }

                var localCandidate = Path.Combine(dir.FullName, "fixtures", relativePath);
                if (File.Exists(localCandidate) || Directory.Exists(localCandidate))
                {
                    return localCandidate;
                }

                dir = dir.Parent;
            }
        }

        throw new FileNotFoundException($"Could not locate fixture '{relativePath}'.");
    }

    /// <summary>Copies the fixtures directory into an isolated temporary folder restoring any <c>.txt</c> or <c>.dir</c> suffixes.</summary>
    /// <returns>The path to the temporary directory.</returns>
    public static string MaterializeFixturesToTempDir()
    {
        var sourceRoot = GetFixturePath(".");
        var targetRoot = Path.Combine(Path.GetTempPath(), "llm-finops-tests-" + Guid.NewGuid().ToString("N"));
        CopyDirectoryWithRestore(sourceRoot, targetRoot);
        return targetRoot;
    }

    private static void CopyDirectoryWithRestore(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var name = Path.GetFileName(file);
            if (name.EndsWith(".txt", StringComparison.Ordinal) && name.IndexOf('.', StringComparison.Ordinal) != name.Length - 4)
            {
                name = name[..^4];
            }

            File.Copy(file, Path.Combine(targetDir, name), overwrite: true);
        }

        foreach (var subDir in Directory.GetDirectories(sourceDir))
        {
            var dirName = Path.GetFileName(subDir);
            if (dirName.EndsWith(".dir", StringComparison.Ordinal))
            {
                dirName = dirName[..^4];
            }

            CopyDirectoryWithRestore(subDir, Path.Combine(targetDir, dirName));
        }
    }
}
