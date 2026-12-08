using CareLink.FollowUp.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace CareLink.FollowUp.Api.Tests;

// One throwaway Postgres for the whole test run, migrated from empty with the
// real migrations, and one in-memory copy of the API pointed at it.
// Each test makes its own facility, so tests don't see each other's data.
public class ApiFixture : IAsyncLifetime
{
    // "Today" for every test: 6 October 2026, 10:00 CAT (the worked-example date).
    public static readonly DateTimeOffset Now = new(2026, 10, 6, 10, 0, 0, TimeSpan.FromHours(2));

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
        {
            web.UseEnvironment("Testing");
            web.UseSetting("ConnectionStrings:CareLink", _db.GetConnectionString());
            web.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now)));
        });

        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CareLinkDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _db.DisposeAsync();
    }

    private class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}

[CollectionDefinition(nameof(ApiCollection))]
public class ApiCollection : ICollectionFixture<ApiFixture>;
