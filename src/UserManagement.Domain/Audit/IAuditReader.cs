namespace UserManagement.Domain.Audit;

/// <summary>
/// Read side of the audit trail. Deliberately separate from <see cref="IAuditLogger"/>: the writer
/// is append-only with a single method and a different set of consumers, so widening it would hand
/// every mutating code path a query surface it must never use.
/// </summary>
public interface IAuditReader
{
    /// <summary>
    /// One newest-first page of events matching <paramref name="query"/>. The query must already
    /// have been through <see cref="AuditReadService.ScopeToActor"/> — this method applies no
    /// authorization of its own.
    /// </summary>
    Task<IReadOnlyList<AuditEvent>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default);
}
