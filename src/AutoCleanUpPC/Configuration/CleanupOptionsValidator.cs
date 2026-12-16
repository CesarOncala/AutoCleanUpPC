using Microsoft.Extensions.Options;

namespace AutoCleanUpPC.Configuration;

/// <summary>Validates <see cref="CleanupOptions"/> at startup (fail fast on a bad config).</summary>
public sealed class CleanupOptionsValidator : IValidateOptions<CleanupOptions>
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan MaxInterval = TimeSpan.FromDays(30);

    private static readonly string[] TooBroadPatterns = ["*", "*.*", "?", "*.?"];

    public ValidateOptionsResult Validate(string? name, CleanupOptions options)
    {
        var errors = new List<string>();

        if (options.Interval < MinInterval || options.Interval > MaxInterval)
        {
            errors.Add($"Interval must be between {MinInterval} and {MaxInterval} (was {options.Interval}).");
        }

        if (string.IsNullOrWhiteSpace(options.ReportFileName)
            || options.ReportFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            errors.Add("ReportFileName must be a valid file name without directories.");
        }

        if (!string.IsNullOrWhiteSpace(options.ReportDirectory))
        {
            ValidatePath("ReportDirectory", options.ReportDirectory, allowDriveRoot: true, errors);
        }

        if (options.TempFolders.Enabled)
        {
            ValidatePaths("TempFolders.Paths", options.TempFolders.Paths, allowDriveRoot: false, errors);
        }

        if (options.BrowserCache.Enabled)
        {
            var browser = options.BrowserCache;
            ValidatePaths("BrowserCache.ProfileRoots", browser.ProfileRoots, allowDriveRoot: false, errors, allowEmpty: true);
            ValidatePaths("BrowserCache.AdditionalPaths", browser.AdditionalPaths, allowDriveRoot: false, errors, allowEmpty: true);

            if (browser.ProfileRoots.Count > 0 && browser.CacheFolderNames.Count == 0)
            {
                errors.Add("BrowserCache.CacheFolderNames must not be empty when ProfileRoots are configured.");
            }

            foreach (var folder in browser.CacheFolderNames)
            {
                if (string.IsNullOrWhiteSpace(folder) || folder.IndexOfAny(['\\', '/', ':']) >= 0 || folder is "." or "..")
                {
                    errors.Add($"BrowserCache.CacheFolderNames entry '{folder}' must be a plain folder name.");
                }
            }

            if (browser.ProcessNames.Count == 0 || browser.ProcessNames.Any(string.IsNullOrWhiteSpace))
            {
                errors.Add("BrowserCache.ProcessNames must list the browser processes to check (e.g. chrome, msedge).");
            }
        }

        if (options.OrphanFiles.Enabled)
        {
            // Orphan-file scans are top-level and pattern based, so a drive root is allowed if explicitly configured.
            ValidatePaths("OrphanFiles.Roots", options.OrphanFiles.Roots, allowDriveRoot: true, errors);

            if (options.OrphanFiles.Patterns.Count == 0)
            {
                errors.Add("OrphanFiles.Patterns must not be empty.");
            }

            foreach (var pattern in options.OrphanFiles.Patterns)
            {
                if (string.IsNullOrWhiteSpace(pattern)
                    || pattern.IndexOfAny(['\\', '/', ':']) >= 0
                    || TooBroadPatterns.Contains(pattern.Trim()))
                {
                    errors.Add($"OrphanFiles.Patterns entry '{pattern}' must be a specific file pattern such as '*.tmp'.");
                }
            }
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    /// <summary>
    /// Folders that must never be the target of a recursive "delete everything" cleanup.
    /// Sub-folders of them (e.g. %SystemRoot%\Temp) are fine.
    /// </summary>
    private static readonly string[] ProtectedFolders =
    [
        "%SystemRoot%", "%SystemRoot%\\System32", "%SystemRoot%\\SysWOW64", "%ProgramFiles%", "%ProgramFiles(x86)%",
        "%ProgramData%", "%USERPROFILE%", "%LOCALAPPDATA%", "%APPDATA%", "%PUBLIC%",
    ];

    internal static bool IsProtectedFolder(string fullPath) =>
        ProtectedFolders.Any(raw =>
            PathExpander.TryExpand(raw, out var protectedPath, out _)
            && string.Equals(protectedPath, fullPath, StringComparison.OrdinalIgnoreCase));

    private static void ValidatePaths(string key, List<string> paths, bool allowDriveRoot, List<string> errors, bool allowEmpty = false)
    {
        if (paths.Count == 0 && !allowEmpty)
        {
            errors.Add($"{key} must not be empty when the category is enabled.");
            return;
        }

        foreach (var path in paths)
        {
            ValidatePath(key, path, allowDriveRoot, errors);
        }
    }

    private static void ValidatePath(string key, string path, bool allowDriveRoot, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            errors.Add($"{key} contains an empty path.");
            return;
        }

        if (!PathExpander.TryExpand(path, out var fullPath, out var error))
        {
            // Variables that do not exist on this machine (e.g. %ProgramFiles(x86)% on 32-bit)
            // are skipped at runtime with a warning; anything else is a configuration error.
            if (!Environment.ExpandEnvironmentVariables(path).Contains('%'))
            {
                errors.Add($"{key}: {error}.");
            }

            return;
        }

        if (!allowDriveRoot && PathExpander.IsDriveRoot(fullPath))
        {
            errors.Add($"{key}: '{path}' resolves to a drive root, which is never allowed for recursive cleanup.");
        }
        else if (!allowDriveRoot && IsProtectedFolder(fullPath))
        {
            errors.Add($"{key}: '{path}' resolves to a protected system or profile folder, which is never allowed for recursive cleanup.");
        }
    }
}
