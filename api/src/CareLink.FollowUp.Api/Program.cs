using CareLink.FollowUp.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("CareLink")
    ?? throw new InvalidOperationException("Connection string 'CareLink' is not configured.");
builder.Services.AddDbContext<CareLinkDbContext>(options =>
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

// Lets the test project start the app with WebApplicationFactory<Program>.
public partial class Program;
