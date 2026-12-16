using System.IO.Abstractions;
using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;

namespace AutoCleanUpPC.Targets;

/// <summary>
/// Empties <c>$Recycle.Bin</c> on every ready fixed/removable drive (all users). Irreversible.
/// Files are deleted through the measuring cleaner, so the freed space is reported and DryRun is honoured.
/// </summary>
public sealed class RecycleBinTarget(IFileSystemCleaner cleaner, IFileSystem fileSystem, ILogger<RecycleBinTarget> logger) : ICleanupTarget
{
    public string Name => "Recycle Bin";

    public bool IsIrreversible => true;

    public bool IsEnabled(CleanupOptions options) => options.RecycleBin.Enabled;

    public Task<TargetResult> ExecuteAsync(CleanupOptions options, CancellationToken cancellationToken)
    {
        var stats = CleanupStats.Empty;
        var drives = 0;

        foreach (var drive in fileSystem.DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || drive.DriveType is not (DriveType.Fixed or DriveType.Removable))
                {
                    continue;
                }
            }
            catch (IOException ex)
            {
                logger.LogDebug(ex, "Drive {Drive} is not accessible", drive.Name);
                continue;
            }

            var recycleBin = fileSystem.Path.Combine(drive.Name, "$Recycle.Bin");
            if (!fileSystem.Directory.Exists(recycleBin))
            {
                continue;
            }

            stats += cleaner.CleanDirectory(recycleBin, "*", recursive: true, options.DryRun, cancellationToken);
            drives++;
        }

        return Task.FromResult(TargetResult.Completed(Name, stats, $"{drives} drive(s)"));
    }
}
