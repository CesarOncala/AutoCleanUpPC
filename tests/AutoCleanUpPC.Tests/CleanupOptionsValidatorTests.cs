using AutoCleanUpPC.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AutoCleanUpPC.Tests;

public sealed class CleanupOptionsValidatorTests
{
    private readonly CleanupOptionsValidator _validator = new();

    private static CleanupOptions LoadShippedDefaults()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "defaults.appsettings.json"))
            .Build();
        return configuration.GetSection(CleanupOptions.SectionName).Get<CleanupOptions>()!;
    }

    private static CleanupOptions ValidOptions() => new()
    {
        TempFolders = { Paths = [@"%TEMP%\AutoCleanUpPC.Tests"] },
        BrowserCache = { ProfileRoots = [], CacheFolderNames = ["Cache"], ProcessNames = ["chrome"] },
        OrphanFiles = { Roots = ["%TEMP%"], Patterns = ["*.tmp"] },
    };

    [Fact]
    public void Shipped_appsettings_are_valid()
    {
        var result = _validator.Validate(null, LoadShippedDefaults());

        Assert.True(result.Succeeded, result.FailureMessage);
    }

    [Fact]
    public void Shipped_appsettings_have_safe_defaults()
    {
        var options = LoadShippedDefaults();

        Assert.Equal(TimeSpan.FromHours(24), options.Interval);
        Assert.True(options.RunOnStart);
        Assert.False(options.DryRun);
        Assert.False(options.AllowIrreversibleActions);

        var roots = options.OrphanFiles.Roots.Select(Environment.ExpandEnvironmentVariables).ToList();
        Assert.DoesNotContain(roots, root => PathExpander.IsDriveRoot(root));
        Assert.DoesNotContain(roots, root => string.Equals(
            Path.TrimEndingDirectorySeparator(root),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            StringComparison.OrdinalIgnoreCase));

        var allPaths = options.TempFolders.Paths
            .Concat(options.BrowserCache.ProfileRoots)
            .Concat(options.OrphanFiles.Roots);
        Assert.DoesNotContain(allPaths, path => path.Contains(@"C:\Users\", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Valid_options_pass() =>
        Assert.True(_validator.Validate(null, ValidOptions()).Succeeded);

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(60 * 60 * 24 * 31)]
    public void Interval_out_of_range_fails(int seconds)
    {
        var options = ValidOptions();
        options.Interval = TimeSpan.FromSeconds(seconds);

        AssertFails(options, "Interval");
    }

    [Theory]
    [InlineData(@"C:\")]
    [InlineData("%SystemRoot%")]
    [InlineData("%USERPROFILE%")]
    [InlineData("%LOCALAPPDATA%")]
    [InlineData(@"relative\path")]
    [InlineData("")]
    public void Dangerous_or_invalid_recursive_folders_fail(string path)
    {
        var options = ValidOptions();
        options.TempFolders.Paths = [path];

        AssertFails(options, "TempFolders.Paths");
    }

    [Fact]
    public void Disabled_category_is_not_validated()
    {
        var options = ValidOptions();
        options.TempFolders.Enabled = false;
        options.TempFolders.Paths = [@"C:\"];

        Assert.True(_validator.Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("*.*")]
    [InlineData(@"..\*.tmp")]
    [InlineData(" ")]
    public void Too_broad_or_invalid_orphan_patterns_fail(string pattern)
    {
        var options = ValidOptions();
        options.OrphanFiles.Patterns = [pattern];

        AssertFails(options, "OrphanFiles.Patterns");
    }

    [Fact]
    public void Browser_cache_requires_process_names_to_check()
    {
        var options = ValidOptions();
        options.BrowserCache.ProcessNames = [];

        AssertFails(options, "BrowserCache.ProcessNames");
    }

    [Fact]
    public void Report_file_name_must_not_contain_a_path()
    {
        var options = ValidOptions();
        options.ReportFileName = @"..\report.txt";

        AssertFails(options, "ReportFileName");
    }

    [Fact]
    public void Invalid_configuration_fails_when_options_are_resolved()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cleanup:Interval"] = "00:00:05",
                ["Cleanup:TempFolders:Enabled"] = "false",
                ["Cleanup:BrowserCache:Enabled"] = "false",
                ["Cleanup:OrphanFiles:Enabled"] = "false",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddOptions<CleanupOptions>().Bind(configuration.GetSection(CleanupOptions.SectionName)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<CleanupOptions>, CleanupOptionsValidator>();
        using var provider = services.BuildServiceProvider();

        var ex = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<CleanupOptions>>().Value);
        Assert.Contains("Interval", ex.Message);
    }

    private void AssertFails(CleanupOptions options, string expectedKey)
    {
        var result = _validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(expectedKey, result.FailureMessage);
    }
}
