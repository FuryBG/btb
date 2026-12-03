using Betty.ConsoleApp;
using Betty.ConsoleApp.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    // look for appsettings.json next to the executable
    ContentRootPath = AppContext.BaseDirectory
});

// the console belongs to the player, so logs go to the debug output only
builder.Logging.ClearProviders();
builder.Logging.AddDebug();

builder.Services.AddBettyConsole(builder.Configuration);

// checks the registrations when the host is built: nothing is missing, and no singleton holds a scoped service
builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
{
    ValidateOnBuild = true,
    ValidateScopes = true
}));

using var host = builder.Build();

// checks the configuration (an invalid one throws here) and starts the outbox retries of the wallet and of betting
await host.StartAsync();

var stopRequested = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;

// the session with the player: it ends on "exit", or when the app is asked to stop (Ctrl+C)
await host.Services.GetRequiredService<CommandLoop>().RunAsync(stopRequested);

// the loop has just printed "Press any key to exit."; no key can be read when the input is redirected
if (!stopRequested.IsCancellationRequested && !Console.IsInputRedirected)
{
    Console.ReadKey(intercept: true);
}

await host.StopAsync();
