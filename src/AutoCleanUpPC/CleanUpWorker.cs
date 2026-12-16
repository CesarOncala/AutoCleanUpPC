using AutoCleanUpPC.Configuration;
using Microsoft.Extensions.Options;

namespace AutoCleanUpPC;

/// <summary>Schedules cleanup runs: optionally once at start-up, then every <see cref="CleanupOptions.Interval"/>.</summary>
public sealed class CleanUpWorker(
    ICleanupRunner runner,
    IOptions<CleanupOptions> options,
    TimeProvider timeProvider,
    ILogger<CleanUpWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        logger.LogInformation(
            "AutoCleanUpPC started: Interval={Interval}, RunOnStart={RunOnStart}, DryRun={DryRun}, AllowIrreversibleActions={AllowIrreversible}",
            settings.Interval, settings.RunOnStart, settings.DryRun, settings.AllowIrreversibleActions);

        try
        {
            if (settings.RunOnStart)
            {
                await RunOnceAsync(stoppingToken);
            }

            using var timer = new PeriodicTimer(settings.Interval, timeProvider);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await runner.RunAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // One failed run must not stop the service; the next run is still scheduled.
            logger.LogError(ex, "Cleanup run failed");
        }
    }
}
