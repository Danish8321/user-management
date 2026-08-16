using UserManagement.Domain.Groups;

namespace UserManagement.Domain.Roles;

/// <summary>
/// Scope/authorization rules for custom-role actions. Pure decision logic — no I/O, no Keycloak
/// dependency. Two rules, mirroring <see cref="UserManagement.Domain.Groups.GroupService"/>:
///   - role *definition* (create/delete/edit permissions): Client Admin only for their own
///     client's roles; Global is Operation-Admin-only.
///   - role *assignment*: unlike group membership, a custom role has no Global-group carve-out —
///     its own scope IS the assignment scope, so Client Admin may only assign their own client's
///     roles to their own client's users.
/// Plus a rule with no group equivalent: a custom role's admin-app permission client-roles must
/// never exceed the assignee's base-role ceiling.
/// </summary>
public static class CustomRoleService
{
    public static void EnsureCanManageRoleDefinition(BaseRole actingRole, string? actingClientId, CustomRoleScope roleScope)
    {
        switch (actingRole)
        {
            case BaseRole.OperationAdmin:
                return;

            case BaseRole.ClientAdmin:
                if (roleScope.Kind == CustomRoleScopeKind.Global)
                {
                    throw new CustomRoleAccessDeniedException("Client Admin cannot create, delete, or reconfigure org-wide custom roles.");
                }

                if (roleScope.ClientId != actingClientId)
                {
                    throw new CustomRoleAccessDeniedException("Client Admin cannot manage another client's custom roles.");
                }

                return;

            case BaseRole.Client:
            default:
                throw new CustomRoleAccessDeniedException("Only Operation Admin or Client Admin may manage custom roles.");
        }
    }

    public static void EnsureCanAssignRole(
        BaseRole actingRole, string? actingClientId, CustomRoleScope roleScope, string targetUserClientId)
    {
        switch (actingRole)
        {
            case BaseRole.OperationAdmin:
                return;

            case BaseRole.ClientAdmin:
                if (roleScope.Kind == CustomRoleScopeKind.Global)
                {
                    throw new CustomRoleAccessDeniedException("Client Admin cannot assign an org-wide custom role.");
                }

                if (roleScope.ClientId != actingClientId)
                {
                    throw new CustomRoleAccessDeniedException("Client Admin cannot assign another client's custom role.");
                }

                if (targetUserClientId != actingClientId)
                {
                    throw new CustomRoleAccessDeniedException("Client Admin cannot assign a custom role to a user outside their own client.");
                }

                return;

            case BaseRole.Client:
            default:
                throw new CustomRoleAccessDeniedException("Only Operation Admin or Client Admin may assign custom roles.");
        }
    }

    /// <summary>
    /// The caller supplies the assignee's allowed admin-app permission set (the ceiling for their
    /// base role) rather than this owning a hardcoded permission catalog — same reasoning as
    /// <see cref="GroupService.EnsureSingleAppScope"/> taking scope values instead of looking them up.
    /// </summary>
    public static void EnsureNoBaseRoleEscalation(
        IReadOnlyCollection<string> grantedAdminPermissions, IReadOnlyCollection<string> allowedForAssigneeBaseRole)
    {
        var disallowed = grantedAdminPermissions.Except(allowedForAssigneeBaseRole).ToList();
        if (disallowed.Count > 0)
        {
            throw new BaseRoleEscalationException(
                $"Custom role grants admin-app permission(s) beyond the assignee's base-role ceiling: {string.Join(", ", disallowed)}.");
        }
    }
}
