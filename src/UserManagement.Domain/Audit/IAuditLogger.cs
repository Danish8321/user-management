namespace UserManagement.Domain.Audit;

/// <summary>Appends audit events. Callers (Api layer controllers) invoke this after a mutating action succeeds.</summary>
public interface IAuditLogger
{
    Task LogAsync(AuditEvent auditEvent, CancellationToken cancellationToken = default);
}
