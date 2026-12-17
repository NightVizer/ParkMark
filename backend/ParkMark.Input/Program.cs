using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ParkMark.BusinessLogic;
using ParkMark.DataAccess;
using ParkMark.DataAccess.Interfaces;
using ParkMark.DataAccess.Repositories;
using ParkMark.DataAccess.Transactions;
using ParkMark.ExternalChannels;
using ParkMark.ExternalChannels.WebPush;
using ParkMark.Input.Api.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ParkMarkDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("ParkMark")
        ?? throw new InvalidOperationException("Не задана строка подключения ParkMark.");

    options.UseNpgsql(connectionString);
});

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IParkingRepository, ParkingRepository>();
builder.Services.AddScoped<IBookingRepository, BookingRepository>();
builder.Services.AddScoped<IOccupancyEventRepository, OccupancyEventRepository>();
builder.Services.AddScoped<IHistoryRepository, HistoryRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IPushSubscriptionRepository, PushSubscriptionRepository>();
builder.Services.AddScoped<ISchedulerRepository, ScheduledTriggerRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict)
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;
        options.SuppressModelStateInvalidFilter = true;
    });
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer(HttpContractDocumentation.AddDocumentMetadata);
    options.AddOperationTransformer(HttpContractDocumentation.AddOperationMetadata);
});
builder.Services.AddBusinessLogic();

builder.Services.Configure<WebPushOptions>(
    builder.Configuration.GetSection(WebPushOptions.SectionName));
builder.Services.AddExternalChannels();

var app = builder.Build();

app.MapOpenApi();
app.UseSwaggerUI(options =>
{
    options.DocumentTitle = "ParkMark API";
    options.SwaggerEndpoint("../openapi/v1.json", "ParkMark API v1");
});

app.MapControllers();
app.Run();

public partial class Program;
