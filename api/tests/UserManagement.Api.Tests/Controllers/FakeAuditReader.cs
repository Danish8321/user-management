using UserManagement.Domain.Audit;

namespace UserManagement.Api.Tests.Controllers;

/// <summary>
/// Records the query it was handed — the scoping assertions care about what the controller asked
/// for, not about what a database would return for it.
/// </summary>
public sealed class FakeAuditReader : IAuditReader
{
    public AuditQuery? LastQuery { get; private set; }

    public List<AuditEvent> Events { get; } = [];

    public Task<IReadOnlyList<AuditEvent>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
    {
        LastQuery = query;
        return Task.FromResult<IReadOnlyList<AuditEvent>>([.. Events]);
    }
}
