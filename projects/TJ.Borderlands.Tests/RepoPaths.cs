// Repo-relative path discovery for the test harness
// (modernization Phase 0). The harness used to live outside
// the repo with absolute paths to one machine; in the repo it
// finds the checkout by walking up to the solution file, so
// the same build runs on Terry's PC, Aurora's VM, and CI.

using System;
using System.IO;

internal static class RepoPaths
{
    private static string _Root;

    internal static string Root
    {
        get
        {
            if (_Root == null)
            {
                _Root = FindRoot();
            }

            return _Root;
        }
    }

    internal static string SaveEditRoot
    {
        get { return Path.Combine(Root, "projects", "Gibbed.Borderlands2.SaveEdit"); }
    }

    private static string FindRoot()
    {
        var starts = new[]
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory(),
        };

        foreach (var start in starts)
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Borderlands 2.sln")) == true)
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }
        }

        throw new InvalidOperationException(
            "TJ.Borderlands.Tests: could not find the repo root (no 'Borderlands 2.sln' above " +
            AppContext.BaseDirectory + " or " + Directory.GetCurrentDirectory() + ").");
    }

    // Local-only fixtures (Terry's exe copies, real saves, the
    // engine corpus) never ship in the repo. Resolution order:
    // TJ_TEST_FIXTURES env var, a borderlands-editor folder
    // beside the checkout, then ~/workspace/borderlands-editor.
    // Returns the first candidate that exists, else the first
    // candidate path so File.Exists guards and SKIP lines can
    // name what is missing. TJ_TESTS_CI=1 forces the absent
    // path so CI behavior can be rehearsed locally.
    internal static string LocalFixture(string relative)
    {
        var candidates = new System.Collections.Generic.List<string>();

        var envDir = Environment.GetEnvironmentVariable("TJ_TEST_FIXTURES");
        if (string.IsNullOrEmpty(envDir) == false)
        {
            candidates.Add(Path.Combine(envDir, relative));
        }

        candidates.Add(Path.Combine(
            Directory.GetParent(Root).FullName, "borderlands-editor", relative));

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        candidates.Add(Path.Combine(home, "workspace", "borderlands-editor", relative));
        candidates.Add(Path.Combine(home, "workspace", relative));
        if (relative.StartsWith("user-files/") == true)
        {
            candidates.Add(Path.Combine(
                home, "workspace", "user", "files", relative.Substring("user-files/".Length)));
        }

        if (Environment.GetEnvironmentVariable("TJ_TESTS_CI") == "1")
        {
            return Path.Combine(Path.GetTempPath(), "tj-tests-ci-absent", relative);
        }

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate) == true || Directory.Exists(candidate) == true)
            {
                return candidate;
            }
        }

        return candidates[0];
    }
}
