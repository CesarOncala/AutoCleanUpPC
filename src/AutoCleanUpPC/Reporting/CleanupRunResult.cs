using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Targets;

namespace AutoCleanUpPC.Reporting;

public sealed record CleanupRunResult(
    DateTimeOffset StartedAt,
    TimeSpan Duration,
    bool DryRun,
    IReadOnlyList<TargetResult> Targets)
{
    public CleanupStats Total => Targets.Aggregate(CleanupStats.Empty, (sum, target) => sum + target.Stats);
}
