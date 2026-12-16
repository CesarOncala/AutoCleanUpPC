using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Targets;
using AutoCleanUpPC.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;

namespace AutoCleanUpPC.Tests;

public sealed class CleanupRunnerTests
{
    private static CleanupRunner CreateRunner(CleanupOptions options, FakeReportWriter writer, params ICleanupTarget[] targets) =>
        new(targets, new StaticOptionsMonitor<CleanupOptions>(options), writer, TimeProvider.System, NullLogger<CleanupRunner>.Instance);

    [Fact]
    public async Task Irreversible_targets_are_skipped_by_default()
    {
        var safe = new FakeTarget("safe");
        var irreversible = new FakeTarget("recycle bin", irreversible: true);
        var writer = new FakeReportWriter();

        var result = await CreateRunner(new CleanupOptions(), writer, safe, irreversible).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, safe.Executions);
        Assert.Equal(0, irreversible.Executions);
        Assert.Equal(TargetStatus.Skipped, result.Targets[1].Status);
        Assert.Contains("AllowIrreversibleActions", result.Targets[1].Detail);
    }

    [Fact]
    public async Task Irreversible_targets_run_when_explicitly_allowed()
    {
        var irreversible = new FakeTarget("dism", irreversible: true);

        await CreateRunner(new CleanupOptions { AllowIrreversibleActions = true }, new FakeReportWriter(), irreversible)
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, irreversible.Executions);
    }

    [Fact]
    public async Task Dry_run_passes_the_flag_to_every_target_including_irreversible_ones()
    {
        var safe = new FakeTarget("safe");
        var irreversible = new FakeTarget("recycle bin", irreversible: true);
        var writer = new FakeReportWriter();

        var result = await CreateRunner(new CleanupOptions { DryRun = true }, writer, safe, irreversible)
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.True(result.DryRun);
        Assert.True(safe.LastDryRun);
        Assert.True(irreversible.LastDryRun);
        Assert.True(Assert.Single(writer.Written).DryRun);
    }

    [Fact]
    public async Task Disabled_targets_are_skipped()
    {
        var disabled = new FakeTarget("off", enabled: false);

        var result = await CreateRunner(new CleanupOptions(), new FakeReportWriter(), disabled).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, disabled.Executions);
        Assert.Equal(TargetStatus.Skipped, Assert.Single(result.Targets).Status);
    }

    [Fact]
    public async Task A_failing_target_does_not_stop_the_run_and_totals_are_aggregated()
    {
        var failing = new FakeTarget("broken", throws: new IOException("disk on fire"));
        var first = new FakeTarget("first");
        var last = new FakeTarget("last");
        var writer = new FakeReportWriter();

        var result = await CreateRunner(new CleanupOptions(), writer, first, failing, last).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TargetStatus.Failed, result.Targets[1].Status);
        Assert.Equal("disk on fire", result.Targets[1].Detail);
        Assert.Equal(1, last.Executions);
        Assert.Equal(2, result.Total.FilesDeleted);
        Assert.Equal(20, result.Total.BytesFreed);
        Assert.Single(writer.Written);
    }
}
