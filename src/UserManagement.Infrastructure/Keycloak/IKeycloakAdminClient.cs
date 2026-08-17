using UserManagement.Domain.Groups;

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

    /// <summary>Creates a realm role used as a custom role (see issue 001 stories 21-26). <paramref name="attributes"/> carries scope (Global vs Client).</summary>
    Task<KeycloakRole> CreateCompositeRoleAsync(string name, IReadOnlyDictionary<string, IReadOnlyList<string>>? attributes = null, CancellationToken cancellationToken = default);

    Task DeleteRoleAsync(string roleId, CancellationToken cancellationToken = default);

    /// <summary>Replaces the custom role's client-role composites for <paramref name="appClientId"/> with exactly <paramref name="roleNames"/>.</summary>
    Task AssignClientRolesToRoleAsync(string roleId, string appClientId, IReadOnlyCollection<string> roleNames, CancellationToken cancellationToken = default);

    Task AssignRoleToUserAsync(string userId, string roleId, CancellationToken cancellationToken = default);

    Task RemoveRoleFromUserAsync(string userId, string roleId, CancellationToken cancellationToken = default);

    /// <summary>The custom roles (realm roles) directly assigned to the user.</summary>
    Task<IReadOnlyList<KeycloakRole>> GetUserRolesAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>All custom roles (realm roles carrying a "scope" attribute — excludes Keycloak's own built-in realm roles).</summary>
    Task<IReadOnlyList<KeycloakRole>> GetCustomRolesAsync(CancellationToken cancellationToken = default);

    /// <summary>A single custom role by id, including its scope attribute.</summary>
    Task<KeycloakRole> GetCustomRoleAsync(string roleId, CancellationToken cancellationToken = default);

    /// <summary>Groups the user currently belongs to (all apps, unfiltered).</summary>
    Task<IReadOnlyList<KeycloakGroup>> GetUserGroupsAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>The role's composite client-role names for <paramref name="appClientId"/> (empty if it grants that app nothing).</summary>
    Task<IReadOnlyList<string>> GetRoleClientRolesAsync(string roleId, string appClientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The user's base role, read from their realm-role membership. A user holding none of the
    /// three base roles reads as <see cref="BaseRole.Client"/> — the lowest ceiling — so a
    /// half-provisioned user fails closed rather than inheriting admin permissions (ticket 006).
    /// </summary>
    Task<BaseRole> GetUserBaseRoleAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Users currently holding the custom role, needed to re-check the escalation guard when a role's permissions widen.</summary>
    Task<IReadOnlyList<KeycloakGroupMember>> GetRoleMembersAsync(string roleId, CancellationToken cancellationToken = default);
}
