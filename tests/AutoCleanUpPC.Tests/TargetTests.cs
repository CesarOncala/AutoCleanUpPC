using System.IO.Abstractions;
using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Targets;
using AutoCleanUpPC.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;

namespace AutoCleanUpPC.Tests;

public sealed class TargetTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FileSystem _fileSystem = new();
    private readonly FileSystemCleaner _cleaner = new(new FileSystem(), NullLogger<FileSystemCleaner>.Instance);

    public void Dispose() => _temp.Dispose();

    private CleanupOptions BrowserOptions(bool dryRun = false) => new()
    {
        DryRun = dryRun,
        BrowserCache =
        {
            ProfileRoots = [_temp.Combine("User Data")],
            CacheFolderNames = ["Cache"],
            ProcessNames = ["chrome", "msedge"],
        },
    };

    [Fact]
    public async Task Browser_cache_is_skipped_while_the_browser_is_running()
    {
        var cached = _temp.CreateFile(Path.Combine("User Data", "Default", "Cache", "data_1"), 500);
        var target = new BrowserCacheTarget(_cleaner, new FakeProcessChecker("msedge"), _fileSystem, NullLogger<BrowserCacheTarget>.Instance);

        var result = await target.ExecuteAsync(BrowserOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(TargetStatus.Skipped, result.Status);
        Assert.Contains("msedge", result.Detail);
        Assert.True(File.Exists(cached));
    }

    [Fact]
    public async Task Browser_cache_is_cleaned_when_closed_but_code_and_gpu_caches_are_kept()
    {
        var cache1 = _temp.CreateFile(Path.Combine("User Data", "Default", "Cache", "Cache_Data", "f_000001"), 300);
        var cache2 = _temp.CreateFile(Path.Combine("User Data", "Profile 1", "Cache", "data_0"), 200);
        var codeCache = _temp.CreateFile(Path.Combine("User Data", "Default", "Code Cache", "js", "index"), 100);
        var gpuCache = _temp.CreateFile(Path.Combine("User Data", "Default", "GPUCache", "data_0"), 100);
        var target = new BrowserCacheTarget(_cleaner, new FakeProcessChecker(), _fileSystem, NullLogger<BrowserCacheTarget>.Instance);

        var result = await target.ExecuteAsync(BrowserOptions(), TestContext.Current.CancellationToken);

        Assert.Equal(TargetStatus.Completed, result.Status);
        Assert.Equal(new CleanupStats(2, 0, 500), result.Stats);
        Assert.False(File.Exists(cache1));
        Assert.False(File.Exists(cache2));
        Assert.True(File.Exists(codeCache));
        Assert.True(File.Exists(gpuCache));
    }

    [Fact]
    public async Task Temp_folders_expand_environment_variables()
    {
        var variable = "AUTOCLEANUP_TEST_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(variable, _temp.Path);
        try
        {
            var inside = _temp.CreateFile(Path.Combine("cache", "a.bin"), 64);
            var outside = _temp.CreateFile("outside.bin", 64);
            var options = new CleanupOptions { TempFolders = { Paths = [$@"%{variable}%\cache"] } };
            var target = new TempFoldersTarget(_cleaner, NullLogger<TempFoldersTarget>.Instance);

            var result = await target.ExecuteAsync(options, TestContext.Current.CancellationToken);

            Assert.Equal(new CleanupStats(1, 0, 64), result.Stats);
            Assert.False(File.Exists(inside));
            Assert.True(File.Exists(outside));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    [Fact]
    public async Task Temp_folders_skip_unresolved_variables_instead_of_cleaning_the_current_directory()
    {
        var options = new CleanupOptions { TempFolders = { Paths = [@"%AUTOCLEANUP_UNDEFINED_VARIABLE%\x"] } };
        var target = new TempFoldersTarget(_cleaner, NullLogger<TempFoldersTarget>.Instance);

        var result = await target.ExecuteAsync(options, TestContext.Current.CancellationToken);

        Assert.Equal(CleanupStats.Empty, result.Stats);
    }

    [Fact]
    public async Task Orphan_files_only_match_patterns_at_the_top_level()
    {
        var tmp = _temp.CreateFile("a.tmp", 10);
        var log = _temp.CreateFile("b.log", 20);
        var keep = _temp.CreateFile("keep.txt", 30);
        var nested = _temp.CreateFile(Path.Combine("sub", "c.tmp"), 40);
        var options = new CleanupOptions { OrphanFiles = { Roots = [_temp.Path], Patterns = ["*.tmp", "*.log"] } };
        var target = new OrphanFilesTarget(_cleaner, NullLogger<OrphanFilesTarget>.Instance);

        var result = await target.ExecuteAsync(options, TestContext.Current.CancellationToken);

        Assert.Equal(new CleanupStats(2, 0, 30), result.Stats);
        Assert.False(File.Exists(tmp));
        Assert.False(File.Exists(log));
        Assert.True(File.Exists(keep));
        Assert.True(File.Exists(nested));
    }

    [Fact]
    public async Task Dism_dry_run_does_not_start_any_process()
    {
        var runner = new FakeProcessRunner();
        var options = new CleanupOptions { DryRun = true, Dism = { CleanDeliveryOptimization = false } };
        var target = new DismTarget(runner, _cleaner, NullLogger<DismTarget>.Instance);

        var result = await target.ExecuteAsync(options, TestContext.Current.CancellationToken);

        Assert.Empty(runner.Calls);
        Assert.Equal(TargetStatus.Completed, result.Status);
        Assert.Contains("/ResetBase", result.Detail);
    }

    [Theory]
    [InlineData(true, "dism.exe /Online /Cleanup-Image /StartComponentCleanup /ResetBase")]
    [InlineData(false, "dism.exe /Online /Cleanup-Image /StartComponentCleanup")]
    public async Task Dism_runs_component_cleanup_with_configured_reset_base(bool resetBase, string expected)
    {
        var runner = new FakeProcessRunner();
        var options = new CleanupOptions { Dism = { ResetBase = resetBase, CleanDeliveryOptimization = false } };
        var target = new DismTarget(runner, _cleaner, NullLogger<DismTarget>.Instance);

        await target.ExecuteAsync(options, TestContext.Current.CancellationToken);

        Assert.Equal([expected], runner.Calls);
    }

    [Fact]
    public async Task Dism_failure_exit_code_is_reported_as_failed()
    {
        var target = new DismTarget(new FakeProcessRunner(exitCode: 87), _cleaner, NullLogger<DismTarget>.Instance);
        var options = new CleanupOptions { Dism = { CleanDeliveryOptimization = false } };

        var result = await target.ExecuteAsync(options, TestContext.Current.CancellationToken);

        Assert.Equal(TargetStatus.Failed, result.Status);
        Assert.Contains("87", result.Detail);
    }

    [Fact]
    public void Recycle_bin_and_dism_are_flagged_irreversible()
    {
        Assert.True(new RecycleBinTarget(_cleaner, _fileSystem, NullLogger<RecycleBinTarget>.Instance).IsIrreversible);
        Assert.True(new DismTarget(new FakeProcessRunner(), _cleaner, NullLogger<DismTarget>.Instance).IsIrreversible);
        Assert.False(new TempFoldersTarget(_cleaner, NullLogger<TempFoldersTarget>.Instance).IsIrreversible);
    }
}
