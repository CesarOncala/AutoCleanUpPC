using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;

namespace AutoCleanUpPC.Targets;

/// <summary>Deletes every file under the configured temp/cache folders (Windows Temp, %TEMP%, WER, ...).</summary>
public sealed class TempFoldersTarget(IFileSystemCleaner cleaner, ILogger<TempFoldersTarget> logger) : ICleanupTarget
{
    public string Name => "Temp folders";

    public bool IsIrreversible => false;

    public bool IsEnabled(CleanupOptions options) => options.TempFolders.Enabled;

    public Task<TargetResult> ExecuteAsync(CleanupOptions options, CancellationToken cancellationToken)
    {
        var stats = PathCleaning.CleanFolders(
            cleaner, logger, options.TempFolders.Paths, ["*"], recursive: true, options.DryRun, cancellationToken);
        return Task.FromResult(TargetResult.Completed(Name, stats));
    }
}
