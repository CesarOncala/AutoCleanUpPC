namespace AutoCleanUpPC.Configuration;

/// <summary>
/// Root options bound from the <c>Cleanup</c> section of appsettings.json.
/// Scalar defaults live here; list defaults live in appsettings.json because the
/// configuration binder appends to (rather than replaces) pre-populated collections.
/// </summary>
public sealed class CleanupOptions
{
    public const string SectionName = "Cleanup";

    /// <summary>Time between two cleanup runs.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Run a cleanup as soon as the service starts.</summary>
    public bool RunOnStart { get; set; } = true;

    /// <summary>Only measure and report what would be deleted; nothing is touched.</summary>
    public bool DryRun { get; set; }

    /// <summary>
    /// Opt-in for actions that cannot be undone (emptying the Recycle Bin, DISM /resetbase).
    /// Categories flagged as irreversible are skipped unless this is <c>true</c>.
    /// </summary>
    public bool AllowIrreversibleActions { get; set; }

    /// <summary>
    /// Folder where the report is written. Supports environment variables.
    /// Empty means the current user's Documents folder (or %ProgramData%\AutoCleanUpPC
    /// when running under a system account without a Documents folder).
    /// </summary>
    public string? ReportDirectory { get; set; }

    /// <summary>Report file name. The previous report is replaced atomically.</summary>
    public string ReportFileName { get; set; } = "AutoCleanUp_Report.txt";

    public FolderCleanupOptions TempFolders { get; set; } = new();

    public BrowserCacheOptions BrowserCache { get; set; } = new();

    public OrphanFilesOptions OrphanFiles { get; set; } = new();

    public CategoryOptions RecycleBin { get; set; } = new();

    public DismOptions Dism { get; set; } = new();
}

public class CategoryOptions
{
    public bool Enabled { get; set; } = true;
}

/// <summary>Folders whose files are all deleted (recursively). Folders themselves are kept.</summary>
public sealed class FolderCleanupOptions : CategoryOptions
{
    public List<string> Paths { get; set; } = [];
}

/// <summary>Browser profile caches, cleaned only while the browser is closed.</summary>
public sealed class BrowserCacheOptions : CategoryOptions
{
    /// <summary>"User Data" folders; every profile below them is inspected.</summary>
    public List<string> ProfileRoots { get; set; } = [];

    /// <summary>Cache sub-folder names inside each profile (e.g. "Cache").</summary>
    public List<string> CacheFolderNames { get; set; } = [];

    /// <summary>Process names (without .exe) that block the cleanup while running.</summary>
    public List<string> ProcessNames { get; set; } = [];

    /// <summary>Extra cache folders cleaned under the same browser-closed rule.</summary>
    public List<string> AdditionalPaths { get; set; } = [];
}

/// <summary>Files matching <see cref="Patterns"/> directly inside <see cref="Roots"/> (not recursive).</summary>
public sealed class OrphanFilesOptions : CategoryOptions
{
    public List<string> Roots { get; set; } = [];

    public List<string> Patterns { get; set; } = [];
}

/// <summary>DISM component store cleanup and Delivery Optimization cache.</summary>
public sealed class DismOptions : CategoryOptions
{
    /// <summary>Pass /resetbase (removes the ability to uninstall superseded updates).</summary>
    public bool ResetBase { get; set; } = true;

    /// <summary>Also clear %SystemRoot%\SoftwareDistribution\DeliveryOptimization.</summary>
    public bool CleanDeliveryOptimization { get; set; } = true;
}
