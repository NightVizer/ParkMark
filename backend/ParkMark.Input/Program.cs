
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

using ParkMark.Input.Hosting;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddInput(builder.Configuration);

builder.Services.Configure<WebPushOptions>(
    builder.Configuration.GetSection(WebPushOptions.SectionName));
builder.Services.AddExternalChannels();

var app = builder.Build();
app.UseInput();
app.Run();

public partial class Program;
