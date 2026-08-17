using UserManagement.Domain.Audit;
using UserManagement.Infrastructure.Audit;

namespace UserManagement.Api.Tests.Audit;

/// <summary>
/// Reader behaviour against real Postgres. Its own container (IClassFixture is per-class), so the
/// seeded rows below are the only rows in the table and count assertions are safe.
/// </summary>
public sealed class EfAuditReaderTests(AuditDbContainerFixture fixture) : IClassFixture<AuditDbContainerFixture>, IAsyncLifetime
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public async ValueTask InitializeAsync()
    {
        if (fixture.Db.AuditEvents.Any())
        {
            return;
        }

        fixture.Db.AuditEvents.AddRange(
            new AuditEvent { Actor = "op", Target = "g1", Action = "CreateGroup", Timestamp = Base, ClientId = "acme" },
            new AuditEvent { Actor = "op", Target = "g2", Action = "DeleteGroup", Timestamp = Base.AddHours(1), ClientId = "acme" },
            new AuditEvent { Actor = "op", Target = "g3", Action = "CreateGroup", Timestamp = Base.AddHours(2), ClientId = "other" },
            new AuditEvent { Actor = "op", Target = "g4", Action = "CreateGroup", Timestamp = Base.AddHours(3), ClientId = null });

        await fixture.Db.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task QueryAsync_returns_every_event_newest_first_when_no_filter_is_set()
    {
        var reader = new EfAuditReader(fixture.Db);

        var page = await reader.QueryAsync(new AuditQuery(null, null, null, Skip: 0, Take: 50), Ct);

        Assert.Equal(["g4", "g3", "g2", "g1"], page.Select(e => e.Target));
    }

    [Fact]
    public async Task QueryAsync_filters_by_client()
    {
        var reader = new EfAuditReader(fixture.Db);

        var page = await reader.QueryAsync(new AuditQuery("acme", null, null, 0, 50), Ct);

        Assert.Equal(["g2", "g1"], page.Select(e => e.Target));
    }

    [Fact]
    public async Task QueryAsync_filters_by_action()
    {
        var reader = new EfAuditReader(fixture.Db);

        var page = await reader.QueryAsync(new AuditQuery(null, "CreateGroup", null, 0, 50), Ct);

        Assert.Equal(["g4", "g3", "g1"], page.Select(e => e.Target));
    }

    [Fact]
    public async Task QueryAsync_filters_by_target()
    {
        var reader = new EfAuditReader(fixture.Db);

        var page = await reader.QueryAsync(new AuditQuery(null, null, "g2", 0, 50), Ct);

        Assert.Equal(["g2"], page.Select(e => e.Target));
    }

    [Fact]
    public async Task QueryAsync_combines_filters()
    {
        var reader = new EfAuditReader(fixture.Db);

        var page = await reader.QueryAsync(new AuditQuery("acme", "CreateGroup", null, 0, 50), Ct);

        Assert.Equal(["g1"], page.Select(e => e.Target));
    }

    [Fact]
    public async Task QueryAsync_pages_with_skip_and_take()
    {
        var reader = new EfAuditReader(fixture.Db);

        var page = await reader.QueryAsync(new AuditQuery(null, null, null, Skip: 1, Take: 2), Ct);

        Assert.Equal(["g3", "g2"], page.Select(e => e.Target));
    }

    [Fact]
    public async Task QueryAsync_returns_empty_when_nothing_matches()
    {
        var reader = new EfAuditReader(fixture.Db);

        var page = await reader.QueryAsync(new AuditQuery("nobody", null, null, 0, 50), Ct);

        Assert.Empty(page);
    }
}
