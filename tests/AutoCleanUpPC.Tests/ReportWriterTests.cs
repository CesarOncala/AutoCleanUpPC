using System.IO.Abstractions;
using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Reporting;
using AutoCleanUpPC.Targets;
using AutoCleanUpPC.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;

namespace AutoCleanUpPC.Tests;

public sealed class ReportWriterTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private ReportWriter CreateWriter() => new(
        new FileSystem(),
        new StaticOptionsMonitor<CleanupOptions>(new CleanupOptions { ReportDirectory = _temp.Path, ReportFileName = "report.txt" }),
        NullLogger<ReportWriter>.Instance);

    private static CleanupRunResult SampleResult(bool dryRun = false) => new(
        new DateTimeOffset(2026, 12, 16, 10, 30, 0, TimeSpan.Zero),
        TimeSpan.FromSeconds(42),
        dryRun,
        [
            TargetResult.Completed("Temp folders", new CleanupStats(3, 1, 3 * 1024 * 1024)),
            TargetResult.Skipped("Recycle Bin", "irreversible"),
        ]);

    [Fact]
    public void Overwrites_the_previous_report_without_leaving_temp_files()
    {
        var reportPath = _temp.CreateFile("report.txt", 10);

        var written = CreateWriter().Write(SampleResult());

        Assert.Equal(reportPath, written);
        var content = File.ReadAllText(reportPath);
        Assert.Contains("[Temp folders] COMPLETED: 3 file(s), 3 MB, 1 locked", content);
        Assert.Contains("[Recycle Bin] SKIPPED: irreversible", content);
        Assert.Equal(["report.txt"], Directory.GetFiles(_temp.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void Writes_a_timestamped_report_when_the_current_one_is_locked()
    {
        var reportPath = _temp.CreateFile("report.txt", 10);

        string? written;
        using (new FileStream(reportPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            written = CreateWriter().Write(SampleResult());
        }

        Assert.Equal(_temp.Combine("report_20261216_103000.txt"), written);
        Assert.True(File.Exists(written));
    }

    [Fact]
    public void Dry_run_report_says_nothing_was_deleted()
    {
        var content = ReportWriter.Render(SampleResult(dryRun: true));

        Assert.Contains("DRY RUN", content);
        Assert.Contains("that would be freed", content);
    }
}
