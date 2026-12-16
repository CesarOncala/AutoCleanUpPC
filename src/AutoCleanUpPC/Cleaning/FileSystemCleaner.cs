using System.IO.Abstractions;
using System.Security;

namespace AutoCleanUpPC.Cleaning;

/// <inheritdoc />
public sealed class FileSystemCleaner(IFileSystem fileSystem, ILogger<FileSystemCleaner> logger) : IFileSystemCleaner
{
    public CleanupStats CleanDirectory(string directory, string searchPattern, bool recursive, bool dryRun, CancellationToken cancellationToken = default)
    {
        var directoryInfo = fileSystem.DirectoryInfo.New(directory);
        if (!directoryInfo.Exists)
        {
            logger.LogDebug("Skipping {Directory}: folder does not exist", directory);
            return CleanupStats.Empty;
        }

        var enumerationOptions = new EnumerationOptions
        {
            RecurseSubdirectories = recursive,
            IgnoreInaccessible = true,
            // Include hidden/system files (as the original tool did) but never follow junctions or symlinks.
            AttributesToSkip = FileAttributes.ReparsePoint,
            MatchType = MatchType.Simple,
        };

        int deleted = 0, locked = 0;
        long bytes = 0;

        IEnumerator<IFileInfo> files;
        try
        {
            files = directoryInfo.EnumerateFiles(searchPattern, enumerationOptions).GetEnumerator();
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            logger.LogWarning(ex, "Could not enumerate {Directory}", directory);
            return CleanupStats.Empty;
        }

        using (files)
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                IFileInfo file;
                try
                {
                    if (!files.MoveNext())
                    {
                        break;
                    }

                    file = files.Current;
                }
                catch (Exception ex) when (IsFileSystemError(ex))
                {
                    logger.LogWarning(ex, "Enumeration of {Directory} stopped early", directory);
                    break;
                }

                long size;
                try
                {
                    size = file.Length;
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    continue; // Removed by someone else in the meantime.
                }
                catch (Exception ex) when (IsFileSystemError(ex))
                {
                    locked++;
                    logger.LogDebug(ex, "Could not read {File}", file.FullName);
                    continue;
                }

                if (dryRun)
                {
                    deleted++;
                    bytes += size;
                    continue;
                }

                try
                {
                    file.Delete();
                    deleted++;
                    bytes += size;
                }
                catch (Exception ex) when (IsFileSystemError(ex))
                {
                    locked++;
                    logger.LogDebug(ex, "Could not delete {File} (in use or access denied)", file.FullName);
                }
            }
        }

        var stats = new CleanupStats(deleted, locked, bytes);
        logger.LogDebug(
            "{Directory} ({Pattern}): {Deleted} file(s), {Bytes} {Verb}, {Locked} locked",
            directory, searchPattern, deleted, ByteSize.Format(bytes), dryRun ? "would be freed" : "freed", locked);
        return stats;
    }

    private static bool IsFileSystemError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException;
}
