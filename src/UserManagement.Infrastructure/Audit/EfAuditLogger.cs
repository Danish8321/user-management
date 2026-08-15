using UserManagement.Domain.Audit;

namespace UserManagement.Infrastructure.Audit;

public sealed class EfAuditLogger(AuditDbContext db) : IAuditLogger
{
    public async Task LogAsync(AuditEvent auditEvent, CancellationToken cancellationToken = default)
    {
        db.AuditEvents.Add(auditEvent);
        await db.SaveChangesAsync(cancellationToken);
    }
}
