using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ReleaseForge.Infrastructure;
using ReleaseForge.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace ReleaseForge.Application.Tests.Integration;

/// <summary>
/// One PostgreSQL container for the whole integration suite. The schema is built by applying
/// the real migrations, so these tests also prove that the migration chain runs from scratch.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("releaseforge_test")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private ServiceProvider? _provider;

    public DbContextOptions<AppDbContext> Options { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _container.GetConnectionString()
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        _provider = services.BuildServiceProvider();
        Options = _provider.GetRequiredService<DbContextOptions<AppDbContext>>();

        await using var context = new AppDbContext(Options);
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
            await _provider.DisposeAsync();

        await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
