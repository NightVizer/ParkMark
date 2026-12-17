using ParkMark.Input.Hosting;

var builder = WebApplication.CreateBuilder(args);
// Событие api.request уже пишет маршрут без query string, где SignalR передаёт access-токен.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Services.AddInput(builder.Configuration);

var app = builder.Build();
app.UseInput();
app.Run();

public partial class Program;
