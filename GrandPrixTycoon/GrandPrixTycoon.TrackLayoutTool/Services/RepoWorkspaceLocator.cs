using System.IO;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public static class RepoWorkspaceLocator
{
    public static WorkspacePaths Resolve(string[] args)
    {
        var candidates = new List<string>();
        if (args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]))
            candidates.Add(args[1]);

        candidates.Add(Environment.CurrentDirectory);
        candidates.Add(AppContext.BaseDirectory);

        foreach (var candidate in candidates)
        {
            var resolved = TryResolveFrom(candidate);
            if (resolved is not null)
                return resolved;
        }

        throw new InvalidOperationException(
            "Could not locate the repo root. Pass the repo root as the first command-line argument if auto-discovery fails.");
    }

    private static WorkspacePaths? TryResolveFrom(string startPath)
    {
        var current = new DirectoryInfo(Path.GetFullPath(startPath));
        while (current is not null)
        {
            var solutionPath = Path.Combine(current.FullName, "GrandPrixTycoon.slnx");
            if (File.Exists(solutionPath))
            {
                var repoRoot = current.FullName;
                var trackDb = Path.Combine(repoRoot, "GrandPrixTycoon.App", "Resources", "Raw", "data", "fia_drivers.sqlite");
                var layoutDirectory = Path.Combine(repoRoot, "GrandPrixTycoon.App", "Resources", "Raw", "data", "tracks", "layouts");
                return new WorkspacePaths(repoRoot, trackDb, layoutDirectory);
            }

            current = current.Parent;
        }

        return null;
    }
}
