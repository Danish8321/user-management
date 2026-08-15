using UserManagement.Domain.Audit;

namespace UserManagement.Api.Tests.Controllers;

public sealed class FakeAuditLogger : IAuditLogger
{
    public List<AuditEvent> LoggedEvents { get; } = [];

    public Task LogAsync(AuditEvent auditEvent, CancellationToken cancellationToken = default)
    {
        LoggedEvents.Add(auditEvent);
        return Task.CompletedTask;
    }
}
