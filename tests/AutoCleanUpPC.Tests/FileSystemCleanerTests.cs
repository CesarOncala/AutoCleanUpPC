using System.IO.Abstractions;
using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;

namespace AutoCleanUpPC.Tests;

public sealed class FileSystemCleanerTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly FileSystemCleaner _cleaner = new(new FileSystem(), NullLogger<FileSystemCleaner>.Instance);

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Deletes_only_matching_files_recursively_and_counts_bytes()
    {
        var a = _temp.CreateFile("a.tmp", 100);
        var b = _temp.CreateFile(Path.Combine("sub", "b.tmp"), 50);
        var keep = _temp.CreateFile("keep.txt", 10);
        var lookalike = _temp.CreateFile("c.tmpx", 5);

        var stats = _cleaner.CleanDirectory(_temp.Path, "*.tmp", recursive: true, dryRun: false, TestContext.Current.CancellationToken);

        Assert.Equal(new CleanupStats(FilesDeleted: 2, FilesLocked: 0, BytesFreed: 150), stats);
        Assert.False(File.Exists(a));
        Assert.False(File.Exists(b));
        Assert.True(File.Exists(keep));
        Assert.True(File.Exists(lookalike));
        Assert.True(Directory.Exists(_temp.Combine("sub")), "folders are kept, only files are deleted");
    }

    [Fact]
    public void Non_recursive_cleanup_leaves_sub_folders_untouched()
    {
        _temp.CreateFile("top.log", 20);
        var nested = _temp.CreateFile(Path.Combine("nested", "deep.log"), 30);

        var stats = _cleaner.CleanDirectory(_temp.Path, "*.log", recursive: false, dryRun: false, TestContext.Current.CancellationToken);

        Assert.Equal(new CleanupStats(1, 0, 20), stats);
        Assert.True(File.Exists(nested));
    }

    [Fact]
    public void Locked_file_is_counted_and_does_not_throw()
    {
        var locked = _temp.CreateFile("locked.tmp", 40);
        var free = _temp.CreateFile("free.tmp", 60);

        CleanupStats stats;
        using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            stats = _cleaner.CleanDirectory(_temp.Path, "*", recursive: true, dryRun: false, TestContext.Current.CancellationToken);
        }

        Assert.Equal(new CleanupStats(FilesDeleted: 1, FilesLocked: 1, BytesFreed: 60), stats);
        Assert.True(File.Exists(locked));
        Assert.False(File.Exists(free));
    }

    [Fact]
    public void Dry_run_measures_but_deletes_nothing()
    {
        var files = new[]
        {
            _temp.CreateFile("one.tmp", 1024),
            _temp.CreateFile(Path.Combine("x", "two.tmp"), 2048),
        };

        var stats = _cleaner.CleanDirectory(_temp.Path, "*", recursive: true, dryRun: true, TestContext.Current.CancellationToken);

        Assert.Equal(new CleanupStats(2, 0, 3072), stats);
        Assert.All(files, file => Assert.True(File.Exists(file)));
    }

    [Fact]
    public void Missing_directory_returns_empty_stats()
    {
        var stats = _cleaner.CleanDirectory(_temp.Combine("does-not-exist"), "*", recursive: true, dryRun: false, TestContext.Current.CancellationToken);

        Assert.Equal(CleanupStats.Empty, stats);
    }

    [Fact]
    public void Cancellation_stops_the_cleanup()
    {
        var file = _temp.CreateFile("a.tmp", 1);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => _cleaner.CleanDirectory(_temp.Path, "*", recursive: true, dryRun: false, cts.Token));
        Assert.True(File.Exists(file));
    }
}
