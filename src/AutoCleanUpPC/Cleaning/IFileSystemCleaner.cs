namespace AutoCleanUpPC.Cleaning;

public interface IFileSystemCleaner
{
    /// <summary>
    /// Deletes the files that match <paramref name="searchPattern"/> inside <paramref name="directory"/>.
    /// Folders are never removed. Files in use or without permission are counted as locked and skipped;
    /// this method does not throw for I/O or permission errors.
    /// </summary>
    /// <param name="directory">Absolute directory path. A missing directory yields empty stats.</param>
    /// <param name="searchPattern">File pattern such as <c>*</c> or <c>*.tmp</c>.</param>
    /// <param name="recursive">Include sub-folders (reparse points/junctions are never followed).</param>
    /// <param name="dryRun">Only measure; delete nothing.</param>
    CleanupStats CleanDirectory(string directory, string searchPattern, bool recursive, bool dryRun, CancellationToken cancellationToken = default);
}
