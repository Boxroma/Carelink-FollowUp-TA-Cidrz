using System.Text.Json;
using CareLink.FollowUp.Api.Common;
using CareLink.FollowUp.Api.Data;
using CareLink.FollowUp.Api.FollowUp;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("CareLink")
    ?? throw new InvalidOperationException("Connection string 'CareLink' is not configured.");
builder.Services.AddDbContext<CareLinkDbContext>(options =>
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CatClock>();
builder.Services.AddScoped<FollowUpRepository>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapFollowUpEndpoints();

app.Run();

// Lets the test project start the app with WebApplicationFactory<Program>.
public partial class Program;
