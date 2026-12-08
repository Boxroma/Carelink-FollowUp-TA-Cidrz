using System.Text.Json;
using CareLink.FollowUp.Api.Auth;
using CareLink.FollowUp.Api.Common;
using CareLink.FollowUp.Api.Data;
using CareLink.FollowUp.Api.Facilities;
using CareLink.FollowUp.Api.FollowUp;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Structured JSON logs, one object per line, including the CorrelationId scope.
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o => o.IncludeScopes = true);

var connectionString = builder.Configuration.GetConnectionString("CareLink")
    ?? throw new InvalidOperationException("Connection string 'CareLink' is not configured.");
builder.Services.AddDbContext<CareLinkDbContext>(options =>
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);

builder.Services.AddAuthentication(StaticTokenHandler.Scheme)
    .AddScheme<AuthenticationSchemeOptions, StaticTokenHandler>(StaticTokenHandler.Scheme, null);
builder.Services.AddAuthorization();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CatClock>();
builder.Services.AddScoped<FollowUpRepository>();

var app = builder.Build();

app.UseMiddleware<RequestLogging>();
// Any unhandled exception becomes a 500 in the standard error shape. The
// framework logs the exception; Npgsql leaves row data out of its error
// messages unless "Include Error Detail" is switched on, which we never do.
app.UseExceptionHandler(error => error.Run(http => ApiError.Internal(http).ExecuteAsync(http)));
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapFollowUpEndpoints();
app.MapFacilityEndpoints();

app.Run();

// Lets the test project start the app with WebApplicationFactory<Program>.
public partial class Program;
