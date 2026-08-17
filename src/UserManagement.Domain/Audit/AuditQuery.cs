namespace UserManagement.Domain.Audit;

/// <summary>
/// A read request against the audit trail. <c>ClientId</c>/<c>Action</c>/<c>Target</c> are optional
/// filters (null = no filter on that field). Never run a caller-supplied query directly — pass it
/// through <see cref="AuditReadService.ScopeToActor"/> first.
/// </summary>
public sealed record AuditQuery(string? ClientId, string? Action, string? Target, int Skip, int Take);
