using DepWatch.Commands;
using Spectre.Console.Cli;

var app = new CommandApp<ScanCommand>();
app.Configure(config =>
{
    config.SetApplicationName("depwatch");
    config.SetApplicationVersion("0.1.0");
});

return await app.RunAsync(args);
