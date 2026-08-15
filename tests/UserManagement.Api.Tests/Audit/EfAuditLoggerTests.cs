using Microsoft.EntityFrameworkCore;
using UserManagement.Domain.Audit;
using UserManagement.Infrastructure.Audit;

namespace UserManagement.Api.Tests.Audit;

public sealed class EfAuditLoggerTests(AuditDbContainerFixture fixture) : IClassFixture<AuditDbContainerFixture>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LogAsync_persists_the_event_with_all_fields()
    {
        var logger = new EfAuditLogger(fixture.Db);
        var timestamp = DateTimeOffset.UtcNow;

        await logger.LogAsync(new AuditEvent
        {
            Actor = "OperationAdmin:-",
            Target = "group-1",
            Action = "CreateGroup",
            Before = null,
            After = """{"name":"team-a"}""",
            Timestamp = timestamp,
            ClientId = "acme",
        }, Ct);

        var stored = await fixture.Db.AuditEvents.SingleAsync(e => e.Target == "group-1", Ct);
        Assert.Equal("OperationAdmin:-", stored.Actor);
        Assert.Equal("CreateGroup", stored.Action);
        Assert.Equal("""{"name":"team-a"}""", stored.After);
        Assert.Equal("acme", stored.ClientId);
        Assert.Equal(timestamp, stored.Timestamp);
    }

    [Fact]
    public async Task LogAsync_appends_without_overwriting_prior_events()
    {
        var logger = new EfAuditLogger(fixture.Db);

        await logger.LogAsync(new AuditEvent
        {
            Actor = "a", Target = "append-target", Action = "First", Timestamp = DateTimeOffset.UtcNow,
        }, Ct);
        await logger.LogAsync(new AuditEvent
        {
            Actor = "a", Target = "append-target", Action = "Second", Timestamp = DateTimeOffset.UtcNow,
        }, Ct);

        var events = await fixture.Db.AuditEvents.Where(e => e.Target == "append-target").ToListAsync(Ct);
        Assert.Equal(2, events.Count);
        Assert.Contains(events, e => e.Action == "First");
        Assert.Contains(events, e => e.Action == "Second");
    }
}
