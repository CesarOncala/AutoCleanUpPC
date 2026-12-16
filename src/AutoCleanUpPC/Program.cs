using System.IO.Abstractions;
using AutoCleanUpPC;
using AutoCleanUpPC.Cleaning;
using AutoCleanUpPC.Configuration;
using AutoCleanUpPC.Infrastructure;
using AutoCleanUpPC.Reporting;
using AutoCleanUpPC.Targets;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    // Services start in %SystemRoot%\System32; read appsettings.json next to the executable instead.
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null,
});

// Logs go to the console when run interactively and to the Windows Event Log (Application) as a service.
builder.Services.AddWindowsService(options => options.ServiceName = "AutoCleanUpPCService");

builder.Services
    .AddOptions<CleanupOptions>()
    .Bind(builder.Configuration.GetSection(CleanupOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<CleanupOptions>, CleanupOptionsValidator>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IFileSystem, FileSystem>();
builder.Services.AddSingleton<IFileSystemCleaner, FileSystemCleaner>();
builder.Services.AddSingleton<IProcessChecker, ProcessChecker>();
builder.Services.AddSingleton<IProcessRunner, ProcessRunner>();
builder.Services.AddSingleton<IReportWriter, ReportWriter>();

// Execution order = registration order.
builder.Services.AddSingleton<ICleanupTarget, TempFoldersTarget>();
builder.Services.AddSingleton<ICleanupTarget, BrowserCacheTarget>();
builder.Services.AddSingleton<ICleanupTarget, OrphanFilesTarget>();
builder.Services.AddSingleton<ICleanupTarget, RecycleBinTarget>();
builder.Services.AddSingleton<ICleanupTarget, DismTarget>();

builder.Services.AddSingleton<ICleanupRunner, CleanupRunner>();
builder.Services.AddHostedService<CleanUpWorker>();

builder.Build().Run();
