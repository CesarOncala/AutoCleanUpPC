using System.Diagnostics;
using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Reporting;
using AutoCleanUpPC.Targets;
using Microsoft.Extensions.Options;

namespace AutoCleanUpPC;

public interface ICleanupRunner
{
    Task<CleanupRunResult> RunAsync(CancellationToken cancellationToken);
}

/// <summary>Runs every enabled target, applies the safety gates, logs a summary and writes the report.</summary>
public sealed class CleanupRunner(
    IEnumerable<ICleanupTarget> targets,
    IOptionsMonitor<CleanupOptions> options,
    IReportWriter reportWriter,
    TimeProvider timeProvider,
    ILogger<CleanupRunner> logger) : ICleanupRunner
{
    public async Task<CleanupRunResult> RunAsync(CancellationToken cancellationToken)
    {
        var current = options.CurrentValue;
        var startedAt = timeProvider.GetLocalNow();
        var stopwatch = Stopwatch.StartNew();
        var results = new List<TargetResult>();

        logger.LogInformation("Cleanup run started (DryRun={DryRun}, AllowIrreversibleActions={AllowIrreversible})",
            current.DryRun, current.AllowIrreversibleActions);

        foreach (var target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await ExecuteTargetAsync(target, current, cancellationToken);
            results.Add(result);

            if (result.Status == TargetStatus.Skipped)
            {
                logger.LogInformation("{Target}: skipped ({Reason})", result.Name, result.Detail);
            }
            else
            {
                logger.LogInformation(
                    "{Target}: {Status}, {Files} file(s), {Size}, {Locked} locked{Detail}",
                    result.Name, result.Status, result.Stats.FilesDeleted, ByteSize.Format(result.Stats.BytesFreed),
                    result.Stats.FilesLocked, result.Detail is null ? string.Empty : $" ({result.Detail})");
            }
        }

        var runResult = new CleanupRunResult(startedAt, stopwatch.Elapsed, current.DryRun, results);
        var total = runResult.Total;

        logger.LogInformation(
            "Cleanup run finished in {Duration}. {Verb} {Files} file(s) / {Size}; {Locked} locked; {Skipped} skipped and {Failed} failed categories{DryRunNote}",
            runResult.Duration, current.DryRun ? "Would delete" : "Deleted", total.FilesDeleted, ByteSize.Format(total.BytesFreed),
            total.FilesLocked, results.Count(r => r.Status == TargetStatus.Skipped), results.Count(r => r.Status == TargetStatus.Failed),
            current.DryRun ? " (dry run: nothing was deleted)" : string.Empty);

        var reportPath = reportWriter.Write(runResult);
        if (reportPath is not null)
        {
            logger.LogInformation("Report written to {ReportPath}", reportPath);
        }

        return runResult;
    }

    private async Task<TargetResult> ExecuteTargetAsync(ICleanupTarget target, CleanupOptions current, CancellationToken cancellationToken)
    {
        if (!target.IsEnabled(current))
        {
            return TargetResult.Skipped(target.Name, "disabled in configuration");
        }

        if (target.IsIrreversible && !current.AllowIrreversibleActions && !current.DryRun)
        {
            return TargetResult.Skipped(target.Name, "irreversible; set Cleanup:AllowIrreversibleActions to true to enable");
        }

        try
        {
            return await target.ExecuteAsync(current, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "{Target} failed", target.Name);
            return TargetResult.Failed(target.Name, ex.Message);
        }
    }
}
