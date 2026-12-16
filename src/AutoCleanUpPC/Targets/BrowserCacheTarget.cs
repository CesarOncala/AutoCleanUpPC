using System.IO.Abstractions;
using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Infrastructure;

namespace AutoCleanUpPC.Targets;

/// <summary>
/// Cleans the "Cache" folder of every Chrome/Edge profile, but only while the browsers are closed,
/// so active tabs are not broken. Code Cache and GPUCache are deliberately left alone.
/// </summary>
public sealed class BrowserCacheTarget(
    IFileSystemCleaner cleaner,
    IProcessChecker processChecker,
    IFileSystem fileSystem,
    ILogger<BrowserCacheTarget> logger) : ICleanupTarget
{
    public string Name => "Browser cache";

    public bool IsIrreversible => false;

    public bool IsEnabled(CleanupOptions options) => options.BrowserCache.Enabled;

    public Task<TargetResult> ExecuteAsync(CleanupOptions options, CancellationToken cancellationToken)
    {
        var browser = options.BrowserCache;

        var running = browser.ProcessNames.Where(processChecker.IsRunning).ToList();
        if (running.Count > 0)
        {
            var reason = $"skipped because {string.Join(", ", running)} is running";
            logger.LogInformation("Browser cache {Reason}", reason);
            return Task.FromResult(TargetResult.Skipped(Name, reason));
        }

        var folders = FindProfileCacheFolders(browser).Concat(browser.AdditionalPaths);
        var stats = PathCleaning.CleanFolders(cleaner, logger, folders, ["*"], recursive: true, options.DryRun, cancellationToken);
        return Task.FromResult(TargetResult.Completed(Name, stats));
    }

    private IEnumerable<string> FindProfileCacheFolders(BrowserCacheOptions browser)
    {
        foreach (var rawRoot in browser.ProfileRoots)
        {
            if (!PathExpander.TryExpand(rawRoot, out var root, out var error))
            {
                logger.LogWarning("Skipping browser profile root: {Error}", error);
                continue;
            }

            if (!fileSystem.Directory.Exists(root))
            {
                continue;
            }

            string[] profiles;
            try
            {
                profiles = fileSystem.Directory.GetDirectories(root);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not list browser profiles in {Root}", root);
                continue;
            }

            foreach (var profile in profiles)
            {
                foreach (var cacheName in browser.CacheFolderNames)
                {
                    var cachePath = fileSystem.Path.Combine(profile, cacheName);
                    if (fileSystem.Directory.Exists(cachePath))
                    {
                        yield return cachePath;
                    }
                }
            }
        }
    }
}
