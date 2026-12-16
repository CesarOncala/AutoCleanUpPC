namespace AutoCleanUpPC.Configuration;

/// <summary>
/// Expands environment variables (%TEMP%, %LOCALAPPDATA%, %USERPROFILE%...) in configured paths
/// and normalises them. Paths that still contain an unresolved variable or that are not
/// fully qualified are rejected, so a typo can never turn into "the current directory".
/// </summary>
public static class PathExpander
{
    public static bool TryExpand(string? rawPath, out string fullPath, out string? error)
    {
        fullPath = string.Empty;

        if (string.IsNullOrWhiteSpace(rawPath))
        {
            error = "path is empty";
            return false;
        }

        var expanded = Environment.ExpandEnvironmentVariables(rawPath.Trim());

        if (expanded.Contains('%'))
        {
            error = $"'{rawPath}' contains an unresolved environment variable";
            return false;
        }

        if (!Path.IsPathFullyQualified(expanded))
        {
            error = $"'{rawPath}' is not an absolute path";
            return false;
        }

        fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(expanded));
        error = null;
        return true;
    }

    /// <summary>True when the path is a volume root such as <c>C:\</c>.</summary>
    public static bool IsDriveRoot(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath);
        return root is not null
            && string.Equals(
                Path.TrimEndingDirectorySeparator(root),
                Path.TrimEndingDirectorySeparator(fullPath),
                StringComparison.OrdinalIgnoreCase);
    }
}
