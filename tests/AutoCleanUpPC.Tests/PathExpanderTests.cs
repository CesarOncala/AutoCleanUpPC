using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Tests.TestSupport;

namespace AutoCleanUpPC.Tests;

public sealed class PathExpanderTests
{
    [Fact]
    public void Expands_environment_variables()
    {
        using var temp = new TempDirectory();
        var variable = "AUTOCLEANUP_TEST_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(variable, temp.Path);
        try
        {
            var ok = PathExpander.TryExpand($@"%{variable}%\cache\", out var fullPath, out var error);

            Assert.True(ok, error);
            Assert.Equal(Path.Combine(temp.Path, "cache"), fullPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    [Theory]
    [InlineData("%TEMP%", "TEMP")]
    [InlineData("%LOCALAPPDATA%", "LOCALAPPDATA")]
    [InlineData("%USERPROFILE%", "USERPROFILE")]
    public void Expands_well_known_profile_variables_without_a_hardcoded_user(string raw, string variable)
    {
        var ok = PathExpander.TryExpand(raw, out var fullPath, out _);

        Assert.True(ok);
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.GetEnvironmentVariable(variable)!)),
            fullPath,
            ignoreCase: true);
    }

    [Theory]
    [InlineData("%AUTOCLEANUP_UNDEFINED_VARIABLE%\\x")]
    [InlineData("relative\\folder")]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_unresolved_relative_or_empty_paths(string raw)
    {
        Assert.False(PathExpander.TryExpand(raw, out _, out var error));
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData(@"C:\", true)]
    [InlineData(@"D:\", true)]
    [InlineData(@"C:\Windows", false)]
    [InlineData(@"C:\Windows\Temp", false)]
    public void Detects_drive_roots(string path, bool expected) =>
        Assert.Equal(expected, PathExpander.IsDriveRoot(path));
}
