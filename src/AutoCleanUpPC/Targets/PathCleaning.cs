using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;

namespace AutoCleanUpPC.Targets;

/// <summary>Shared helper: expands configured paths and cleans them with the file-system cleaner.</summary>
internal static class PathCleaning
{
    /// <summary>
    /// Cleans every configured folder. Unresolvable paths are logged and skipped. As defence in depth
    /// (on top of startup validation), recursive cleanups never run against a drive root.
    /// </summary>
    public static CleanupStats CleanFolders(
        IFileSystemCleaner cleaner,
        ILogger logger,
        IEnumerable<string> rawPaths,
        IReadOnlyCollection<string> patterns,
        bool recursive,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        var total = CleanupStats.Empty;

        foreach (var rawPath in rawPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!PathExpander.TryExpand(rawPath, out var path, out var error))
            {
                logger.LogWarning("Skipping configured path: {Error}", error);
                continue;
            }

            if (recursive && PathExpander.IsDriveRoot(path))
            {
                logger.LogWarning("Refusing to recursively clean drive root {Path}", path);
                continue;
            }

            foreach (var pattern in patterns)
            {
                total += cleaner.CleanDirectory(path, pattern, recursive, dryRun, cancellationToken);
            }
        }

        return total;
    }
}
