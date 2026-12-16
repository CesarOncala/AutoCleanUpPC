using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Infrastructure;

namespace AutoCleanUpPC.Targets;

/// <summary>
/// Runs <c>DISM /Online /Cleanup-Image /StartComponentCleanup [/ResetBase]</c> (WinSxS) and clears the
/// Delivery Optimization cache. /ResetBase is irreversible: superseded updates can no longer be uninstalled.
/// </summary>
public sealed class DismTarget(
    IProcessRunner processRunner,
    IFileSystemCleaner cleaner,
    ILogger<DismTarget> logger) : ICleanupTarget
{
    private const string DeliveryOptimizationPath = @"%SystemRoot%\SoftwareDistribution\DeliveryOptimization";

    /// <summary>DISM exit code meaning "success, restart required".</summary>
    private const int RestartRequired = 3010;

    public string Name => "DISM / Delivery Optimization";

    public bool IsIrreversible => true;

    public bool IsEnabled(CleanupOptions options) => options.Dism.Enabled;

    public async Task<TargetResult> ExecuteAsync(CleanupOptions options, CancellationToken cancellationToken)
    {
        var dism = options.Dism;
        var arguments = "/Online /Cleanup-Image /StartComponentCleanup" + (dism.ResetBase ? " /ResetBase" : string.Empty);
        var stats = CleanupStats.Empty;

        if (options.DryRun)
        {
            if (dism.CleanDeliveryOptimization)
            {
                stats = CleanDeliveryOptimization(dryRun: true, cancellationToken);
            }

            return TargetResult.Completed(Name, stats, $"dry run: would run dism.exe {arguments}");
        }

        var result = await processRunner.RunAsync("dism.exe", arguments, cancellationToken);
        var dismSucceeded = result.ExitCode is 0 or RestartRequired;
        if (!dismSucceeded)
        {
            logger.LogWarning("DISM exited with code {ExitCode}: {Output}", result.ExitCode, result.Output);
        }

        if (dism.CleanDeliveryOptimization)
        {
            // The Delivery Optimization service keeps its cache open; stop it while cleaning and always restart it.
            await processRunner.RunAsync("net.exe", "stop dosvc", cancellationToken);
            try
            {
                stats = CleanDeliveryOptimization(dryRun: false, cancellationToken);
            }
            finally
            {
                await processRunner.RunAsync("net.exe", "start dosvc", CancellationToken.None);
            }
        }

        var detail = $"DISM exit code {result.ExitCode}";
        return dismSucceeded
            ? TargetResult.Completed(Name, stats, detail)
            : TargetResult.Failed(Name, detail, stats);
    }

    private CleanupStats CleanDeliveryOptimization(bool dryRun, CancellationToken cancellationToken) =>
        PathCleaning.CleanFolders(cleaner, logger, [DeliveryOptimizationPath], ["*"], recursive: true, dryRun, cancellationToken);
}
