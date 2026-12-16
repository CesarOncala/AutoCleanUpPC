using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;

namespace AutoCleanUpPC.Targets;

/// <summary>Deletes files matching the configured patterns (*.tmp, *.log, ...) directly inside each root (not recursive).</summary>
public sealed class OrphanFilesTarget(IFileSystemCleaner cleaner, ILogger<OrphanFilesTarget> logger) : ICleanupTarget
{
    public string Name => "Orphan files";

    public bool IsIrreversible => false;

    public bool IsEnabled(CleanupOptions options) => options.OrphanFiles.Enabled;

    public Task<TargetResult> ExecuteAsync(CleanupOptions options, CancellationToken cancellationToken)
    {
        var stats = PathCleaning.CleanFolders(
            cleaner, logger, options.OrphanFiles.Roots, options.OrphanFiles.Patterns, recursive: false, options.DryRun, cancellationToken);
        return Task.FromResult(TargetResult.Completed(Name, stats));
    }
}
