namespace UserManagement.Domain.Groups;

/// <summary>
/// Scope/authorization rules for group actions. Pure decision logic — no I/O, no Keycloak
/// dependency. Callers (the Api layer) invoke these Ensure* methods before calling
/// IKeycloakAdminClient; a passing call means the action is allowed, a thrown exception means
/// it's rejected. Two different scope rules apply, per the spec:
///   - group *definition* (create/delete/assign features): Client Admin only for their own
///     client's groups; Global is Operation-Admin-only.
///   - group *membership*: Client Admin may also manage membership of Global groups (story 9),
///     and may only add/remove users belonging to their own client.
/// </summary>
public static class GroupService
{
    public static void EnsureCanManageGroupDefinition(BaseRole actingRole, string? actingClientId, GroupScope groupScope)
    {
        switch (actingRole)
        {
            case BaseRole.OperationAdmin:
                return;

            case BaseRole.ClientAdmin:
                if (groupScope.Kind == GroupScopeKind.Global)
                {
                    throw new GroupAccessDeniedException("Client Admin cannot create, delete, or reconfigure Global groups.");
                }

                if (groupScope.ClientId != actingClientId)
                {
                    throw new GroupAccessDeniedException("Client Admin cannot manage another client's groups.");
                }

                return;

            case BaseRole.Client:
            default:
                throw new GroupAccessDeniedException("Only Operation Admin or Client Admin may manage groups.");
        }
    }

    public static void EnsureCanManageMembership(
        BaseRole actingRole, string? actingClientId, GroupScope groupScope, string targetUserClientId)
    {
        switch (actingRole)
        {
            case BaseRole.OperationAdmin:
                return;

            case BaseRole.ClientAdmin:
                var groupIsAccessible = groupScope.Kind == GroupScopeKind.Global || groupScope.ClientId == actingClientId;
                if (!groupIsAccessible)
                {
                    throw new GroupAccessDeniedException("Client Admin cannot manage membership of another client's group.");
                }

                if (targetUserClientId != actingClientId)
                {
                    throw new GroupAccessDeniedException("Client Admin cannot add or remove users outside their own client.");
                }

                return;

            case BaseRole.Client:
            default:
                throw new GroupAccessDeniedException("Only Operation Admin or Client Admin may manage group membership.");
        }
    }

    /// <summary>
    /// A group is scoped to exactly one consuming app: once it has been assigned feature
    /// client-roles for an app, later assignments must target the same app.
    /// </summary>
    public static void EnsureSingleAppScope(string? groupAppClientId, string targetAppClientId)
    {
        if (groupAppClientId is not null && groupAppClientId != targetAppClientId)
        {
            throw new CrossAppGroupAssignmentException(
                $"Group is already scoped to app '{groupAppClientId}' and cannot also carry roles for '{targetAppClientId}'.");
        }
    }
}
