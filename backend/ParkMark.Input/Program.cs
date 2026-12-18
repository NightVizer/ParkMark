using ParkMark.Input.Hosting;

var prepareDatabase = args.FirstOrDefault() == "--prepare-database";
var seedDemoParking = prepareDatabase && args.Contains("--seed-demo-parking", StringComparer.Ordinal);
var configurationArgs = prepareDatabase
    ? args.Skip(1).Where(arg => arg != "--seed-demo-parking").ToArray()
    : args;
var builder = WebApplication.CreateBuilder(configurationArgs);
// Событие api.request уже пишет маршрут без query string, где SignalR передаёт access-токен.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Services.AddInput(builder.Configuration);

var app = builder.Build();
if (prepareDatabase)
{
    await using (app)
        await DatabasePreparation.RunAsync(app.Services, app.Configuration, seedDemoParking);
    return;
}

app.UseInput();
app.Run();

public partial class Program;
