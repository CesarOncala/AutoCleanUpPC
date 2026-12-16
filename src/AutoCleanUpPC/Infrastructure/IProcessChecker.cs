using System.Diagnostics;

namespace AutoCleanUpPC.Infrastructure;

/// <summary>Abstraction over "is this process running?" so the browser check can be unit-tested.</summary>
public interface IProcessChecker
{
    bool IsRunning(string processName);
}

public sealed class ProcessChecker : IProcessChecker
{
    public bool IsRunning(string processName)
    {
        var processes = Process.GetProcessesByName(processName);
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }
}
