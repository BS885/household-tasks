using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace HouseholdTasks.Tests;

// Starts one real Postgres in Docker for all the tests that use it, applies the real
// migration on it, and removes it at the end. Shared through the "Postgres" collection below.
public class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    private ServiceProvider? _provider;
    private IServiceScope? _scope;
    private DbContextOptions<AppDbContext>? _options;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // Take the options from the real AddData, so the tests also prove that AddData works
        // (Postgres provider and snake_case names).
        var services = new ServiceCollection();
        services.AddData(_container.GetConnectionString());
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _options = _scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();

        await using var db = CreateDbContext(new NoCurrentHousehold());
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        _scope?.Dispose();
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }

        await _container.DisposeAsync();
    }

    // Lets a test start the whole web app on this same database.
    public string ConnectionString => _container.GetConnectionString();

    // A new DbContext on the shared database, acting as the given household.
    public AppDbContext CreateDbContext(ICurrentHousehold household) => new(_options!, household);
}

// Test classes marked with [Collection("Postgres")] share one PostgresFixture (one container).
[CollectionDefinition("Postgres")]
public class PostgresCollection : ICollectionFixture<PostgresFixture>
{
}
