using AutoCleanUpPC;
using AutoCleanUpPC.Configuration;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    // Services start in %SystemRoot%\System32; read appsettings.json next to the executable instead.
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null,
});

builder.Services.AddWindowsService(options => options.ServiceName = "AutoCleanUpPCService");

builder.Services
    .AddOptions<CleanupOptions>()
    .Bind(builder.Configuration.GetSection(CleanupOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<CleanupOptions>, CleanupOptionsValidator>();

builder.Services.AddHostedService<CleanUpWorker>();

builder.Build().Run();
