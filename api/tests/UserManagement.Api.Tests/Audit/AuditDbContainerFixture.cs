using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using UserManagement.Infrastructure.Audit;

namespace UserManagement.Api.Tests.Audit;

/// <summary>Real Postgres (Testcontainers), migrated via EF Core, matching the real schema.sh-applied schema.</summary>
public sealed class AuditDbContainerFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public AuditDbContext Db { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<AuditDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        Db = new AuditDbContext(options);
        await Db.Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await _container.DisposeAsync();
    }
}
