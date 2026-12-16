using System.Diagnostics;

namespace AutoCleanUpPC.Infrastructure;

public sealed record ProcessResult(int ExitCode, string Output);

/// <summary>Runs external tools (DISM, net.exe) hidden and captures their output.</summary>
public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string fileName, string arguments, CancellationToken cancellationToken);
}

public sealed class ProcessRunner(ILogger<ProcessRunner> logger) : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(string fileName, string arguments, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        logger.LogInformation("Running {FileName} {Arguments}", fileName, arguments);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start {fileName}.");

        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);

        // On cancellation we stop waiting but do not kill the tool: interrupting DISM mid-operation is worse.
        await process.WaitForExitAsync(cancellationToken);
        var output = (await stdout + Environment.NewLine + await stderr).Trim();

        logger.LogDebug("{FileName} exited with code {ExitCode}: {Output}", fileName, process.ExitCode, output);
        return new ProcessResult(process.ExitCode, output);
    }
}
