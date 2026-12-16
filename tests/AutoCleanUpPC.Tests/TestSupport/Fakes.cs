using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Infrastructure;
using AutoCleanUpPC.Reporting;
using AutoCleanUpPC.Targets;
using Microsoft.Extensions.Options;

namespace AutoCleanUpPC.Tests.TestSupport;

public sealed class FakeProcessChecker(params string[] runningProcesses) : IProcessChecker
{
    public bool IsRunning(string processName) =>
        runningProcesses.Contains(processName, StringComparer.OrdinalIgnoreCase);
}

public sealed class FakeProcessRunner(int exitCode = 0) : IProcessRunner
{
    public List<string> Calls { get; } = [];

    public Task<ProcessResult> RunAsync(string fileName, string arguments, CancellationToken cancellationToken)
    {
        Calls.Add($"{fileName} {arguments}");
        return Task.FromResult(new ProcessResult(exitCode, string.Empty));
    }
}

public sealed class FakeReportWriter : IReportWriter
{
    public List<CleanupRunResult> Written { get; } = [];

    public string? Write(CleanupRunResult result)
    {
        Written.Add(result);
        return "fake-report.txt";
    }
}

public sealed class FakeTarget(string name, bool irreversible = false, bool enabled = true, Exception? throws = null) : ICleanupTarget
{
    public int Executions { get; private set; }

    public bool? LastDryRun { get; private set; }

    public string Name => name;

    public bool IsIrreversible => irreversible;

    public bool IsEnabled(CleanupOptions options) => enabled;

    public Task<TargetResult> ExecuteAsync(CleanupOptions options, CancellationToken cancellationToken)
    {
        Executions++;
        LastDryRun = options.DryRun;
        if (throws is not null)
        {
            throw throws;
        }

        return Task.FromResult(TargetResult.Completed(Name, new CleanupStats(1, 0, 10)));
    }
}

public sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue => value;

    public T Get(string? name) => value;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}
