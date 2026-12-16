using ParkMark.Input.Hosting;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddInput(builder.Configuration);

var app = builder.Build();
app.UseInput();
app.Run();

public partial class Program;
