using UserManagement.Domain.Groups;

namespace UserManagement.Domain.Audit;

/// <summary>
/// Scoping rule for audit-trail reads (issue 001 stories 18, 19). Pure decision logic — no I/O.
/// Unlike <see cref="UserManagement.Domain.Roles.CustomRoleService"/>'s write-side rules, a Client
/// Admin asking for another client's events is *narrowed*, not rejected: story 19 asks for "the
/// same audit trail filtered to my own client", so an over-broad filter is a filter to correct,
/// not an attack to refuse. A <see cref="BaseRole.Client"/> caller has no audit story at all and
/// is rejected outright.
/// </summary>
public static class AuditReadService
{
    public static AuditQuery ScopeToActor(BaseRole actingRole, string? actingClientId, AuditQuery requested)
        => actingRole switch
        {
            BaseRole.OperationAdmin => requested,
            BaseRole.ClientAdmin => requested with { ClientId = actingClientId },
            _ => throw new AuditAccessDeniedException("Only Operation Admin or Client Admin may read the audit trail."),
        };
}
