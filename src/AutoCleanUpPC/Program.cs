using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;


namespace AutoCleanUpPC;

public class Program
{
    public static void Main(string[] args)
    {
        CreateHostBuilder(args).Build().Run();
    }

    public static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .UseWindowsService(options =>
            {
                options.ServiceName = "Auto CleanUp PC Service";
            })
            .ConfigureServices((hostContext, services) =>
            {
                services.AddHostedService<CleanUpWorker>();
            });
}
