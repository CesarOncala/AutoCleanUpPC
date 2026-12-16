using System.Globalization;
using System.IO.Abstractions;
using System.Text;
using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;
using Microsoft.Extensions.Options;

namespace AutoCleanUpPC.Reporting;

public interface IReportWriter
{
    /// <summary>Writes the report and returns its path, or <c>null</c> when it could not be written.</summary>
    string? Write(CleanupRunResult result);
}

/// <summary>
/// Writes a plain-text report. The previous report is replaced atomically (write to a temp file, then
/// move over it), so an open viewer is never killed and a half-written report is never left behind.
/// If the file is locked, a timestamped report is written next to it instead.
/// </summary>
public sealed class ReportWriter(
    IFileSystem fileSystem,
    IOptionsMonitor<CleanupOptions> options,
    ILogger<ReportWriter> logger) : IReportWriter
{
    public string? Write(CleanupRunResult result)
    {
        var current = options.CurrentValue;
        var directory = ResolveDirectory(current.ReportDirectory);
        var content = Render(result);

        try
        {
            fileSystem.Directory.CreateDirectory(directory);
            var reportPath = fileSystem.Path.Combine(directory, current.ReportFileName);
            var tempPath = reportPath + ".tmp";

            fileSystem.File.WriteAllText(tempPath, content, Encoding.UTF8);
            try
            {
                fileSystem.File.Move(tempPath, reportPath, overwrite: true);
                return reportPath;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                var stamped = fileSystem.Path.Combine(
                    directory,
                    $"{fileSystem.Path.GetFileNameWithoutExtension(current.ReportFileName)}_{result.StartedAt:yyyyMMdd_HHmmss}{fileSystem.Path.GetExtension(current.ReportFileName)}");
                logger.LogWarning(ex, "{Report} is locked; writing {Fallback} instead", reportPath, stamped);
                fileSystem.File.Move(tempPath, stamped, overwrite: true);
                return stamped;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Could not write the cleanup report to {Directory}", directory);
            return null;
        }
    }

    /// <summary>
    /// Configured directory, else the user's Documents folder. Services running as LocalSystem have no
    /// real Documents folder, so they fall back to %ProgramData%\AutoCleanUpPC.
    /// </summary>
    internal static string ResolveDirectory(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured) && PathExpander.TryExpand(configured, out var path, out _))
        {
            return path;
        }

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrEmpty(documents) && !documents.Contains("systemprofile", StringComparison.OrdinalIgnoreCase))
        {
            return documents;
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "AutoCleanUpPC");
    }

    public static string Render(CleanupRunResult result)
    {
        var culture = CultureInfo.InvariantCulture;
        var total = result.Total;
        var report = new StringBuilder();

        report.AppendLine("==================================================");
        report.AppendLine(result.DryRun ? "   AUTOCLEANUP PC REPORT  (DRY RUN - nothing deleted)" : "   AUTOCLEANUP PC REPORT");
        report.AppendLine(culture, $"   Started : {result.StartedAt:yyyy-MM-dd HH:mm:ss zzz}");
        report.AppendLine(culture, $"   Duration: {result.Duration:hh\\:mm\\:ss}");
        report.AppendLine("==================================================");
        report.AppendLine();

        foreach (var target in result.Targets)
        {
            var line = target.Status switch
            {
                Targets.TargetStatus.Skipped => $"[{target.Name}] SKIPPED: {target.Detail}",
                _ => $"[{target.Name}] {target.Status.ToString().ToUpperInvariant()}: {target.Stats.FilesDeleted} file(s), " +
                     $"{ByteSize.Format(target.Stats.BytesFreed)}, {target.Stats.FilesLocked} locked" +
                     (target.Detail is null ? string.Empty : $" ({target.Detail})"),
            };
            report.AppendLine(line);
        }

        report.AppendLine();
        report.AppendLine("--------------------------------------------------");
        report.AppendLine(culture, $" {(result.DryRun ? "Files that would be deleted" : "Files deleted"),-28}: {total.FilesDeleted}");
        report.AppendLine(culture, $" {"Files locked or in use",-28}: {total.FilesLocked}");
        report.AppendLine(culture, $" {(result.DryRun ? "Space that would be freed" : "Space freed"),-28}: {ByteSize.Format(total.BytesFreed)} ({total.BytesFreed:N0} bytes)");
        report.AppendLine("--------------------------------------------------");

        return report.ToString();
    }
}
