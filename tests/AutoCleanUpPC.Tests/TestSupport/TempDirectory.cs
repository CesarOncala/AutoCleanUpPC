namespace AutoCleanUpPC.Tests.TestSupport;

/// <summary>
/// A unique folder under %TEMP%\AutoCleanUpPC.Tests created for one test and removed afterwards.
/// Tests only ever point the cleaner at folders created this way.
/// </summary>
public sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AutoCleanUpPC.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    /// <summary>Creates a file of <paramref name="size"/> bytes (creating parent folders) and returns its path.</summary>
    public string CreateFile(string relativePath, int size)
    {
        var fullPath = Combine(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath)!);
        File.WriteAllBytes(fullPath, new byte[size]);
        return fullPath;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Best effort; the folder lives under %TEMP%.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
