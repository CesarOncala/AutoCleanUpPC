using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;

namespace AutoCleanUpPC.Targets;

/// <summary>One cleanup category (strategy). Targets are executed in registration order.</summary>
public interface ICleanupTarget
{
    string Name { get; }

    /// <summary>True when the action cannot be undone; requires <see cref="CleanupOptions.AllowIrreversibleActions"/>.</summary>
    bool IsIrreversible { get; }

    bool IsEnabled(CleanupOptions options);

    Task<TargetResult> ExecuteAsync(CleanupOptions options, CancellationToken cancellationToken);
}

public enum TargetStatus
{
    Completed,
    Skipped,
    Failed,
}

public sealed record TargetResult(string Name, TargetStatus Status, CleanupStats Stats, string? Detail = null)
{
    public static TargetResult Completed(string name, CleanupStats stats, string? detail = null) =>
        new(name, TargetStatus.Completed, stats, detail);

    public static TargetResult Skipped(string name, string reason) =>
        new(name, TargetStatus.Skipped, CleanupStats.Empty, reason);

    public static TargetResult Failed(string name, string reason, CleanupStats? stats = null) =>
        new(name, TargetStatus.Failed, stats ?? CleanupStats.Empty, reason);
}
