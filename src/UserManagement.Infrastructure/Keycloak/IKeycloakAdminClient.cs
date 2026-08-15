namespace UserManagement.Infrastructure.Keycloak;

/// <summary>
/// Thin, typed wrapper over the Keycloak Admin REST API for the operations this app needs:
/// groups and their client-role mappings for one consuming app at a time, group membership,
/// and a user's effective client-roles for an app (union across their group memberships).
/// Scope/isolation rules are NOT enforced here — that's the domain layer's job (see GroupService).
/// </summary>
public interface IKeycloakAdminClient
{
    /// <summary>Groups that carry at least one client-role mapping for <paramref name="appClientId"/>.</summary>
    Task<IReadOnlyList<KeycloakGroup>> GetGroupsAsync(string appClientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a group named <paramref name="name"/>. If <paramref name="parentPath"/> is given
    /// (e.g. "/clients/acme"), creates it as a subgroup there, creating any missing ancestor
    /// groups along the way; otherwise creates it top-level.
    /// </summary>
    Task<KeycloakGroup> CreateGroupAsync(string name, string? parentPath = null, CancellationToken cancellationToken = default);

    Task DeleteGroupAsync(string groupId, CancellationToken cancellationToken = default);

    /// <summary>Replaces the group's client-role mappings for <paramref name="appClientId"/> with exactly <paramref name="roleNames"/>.</summary>
    Task AssignClientRolesToGroupAsync(string groupId, string appClientId, IReadOnlyCollection<string> roleNames, CancellationToken cancellationToken = default);

    Task AddUserToGroupAsync(string userId, string groupId, CancellationToken cancellationToken = default);

    Task RemoveUserFromGroupAsync(string userId, string groupId, CancellationToken cancellationToken = default);

    /// <summary>Users currently in the group.</summary>
    Task<IReadOnlyList<KeycloakGroupMember>> GetGroupMembersAsync(string groupId, CancellationToken cancellationToken = default);

    /// <summary>Union of <paramref name="appClientId"/> client-roles the user holds directly or via any group membership.</summary>
    Task<IReadOnlyList<string>> GetEffectiveClientRolesAsync(string appClientId, string userId, CancellationToken cancellationToken = default);
}
