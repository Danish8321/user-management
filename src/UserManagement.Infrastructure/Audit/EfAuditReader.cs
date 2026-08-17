using Microsoft.EntityFrameworkCore;
using UserManagement.Domain.Audit;

namespace UserManagement.Infrastructure.Audit;

/// <summary>
/// EF Core translation of <see cref="AuditQuery"/>. Null filters are skipped rather than compared
/// against null, so "no client filter" returns client-less events too.
/// </summary>
public sealed class EfAuditReader(AuditDbContext db) : IAuditReader
{
    public async Task<IReadOnlyList<AuditEvent>> QueryAsync(
        AuditQuery query, CancellationToken cancellationToken = default)
    {
        var events = db.AuditEvents.AsNoTracking();

        if (query.ClientId is not null)
        {
            events = events.Where(e => e.ClientId == query.ClientId);
        }

        if (query.Action is not null)
        {
            events = events.Where(e => e.Action == query.Action);
        }

        if (query.Target is not null)
        {
            events = events.Where(e => e.Target == query.Target);
        }

        return await events
            .OrderByDescending(e => e.Timestamp)
            .Skip(query.Skip)
            .Take(query.Take)
            .ToListAsync(cancellationToken);
    }
}
