namespace AutoCleanUpPC.Cleaning;

/// <summary>
/// Metrics of a cleanup. In DryRun mode <see cref="FilesDeleted"/> and <see cref="BytesFreed"/>
/// describe what would have been deleted.
/// </summary>
public sealed record CleanupStats(int FilesDeleted, int FilesLocked, long BytesFreed)
{
    public static CleanupStats Empty { get; } = new(0, 0, 0);

    public static CleanupStats operator +(CleanupStats left, CleanupStats right) =>
        new(left.FilesDeleted + right.FilesDeleted,
            left.FilesLocked + right.FilesLocked,
            left.BytesFreed + right.BytesFreed);
}
