using UserManagement.Domain.Groups;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Tests.Controllers;

/// <summary>Records calls and returns canned data — the test fake for controller-level HTTP tests (task 4's seam).</summary>
public sealed class FakeKeycloakAdminClient : IKeycloakAdminClient
{
    public List<(string Name, string? ParentPath)> CreatedGroups { get; } = [];

    /// <summary>Keyed "{appClientId}:{userId}" -> canned effective-roles result for GetEffectiveClientRolesAsync.</summary>
    public Dictionary<string, IReadOnlyList<string>> EffectiveRoles { get; } = [];

    /// <summary>Keyed appClientId -> canned result for GetGroupsAsync.</summary>
    public Dictionary<string, IReadOnlyList<KeycloakGroup>> Groups { get; } = [];

    /// <summary>Keyed groupId -> canned result for GetGroupMembersAsync.</summary>
    public Dictionary<string, IReadOnlyList<KeycloakGroupMember>> Members { get; } = [];

    public Task<IReadOnlyList<KeycloakGroup>> GetGroupsAsync(string appClientId, CancellationToken cancellationToken = default)
        => Task.FromResult(Groups.TryGetValue(appClientId, out var groups) ? groups : []);

    public Task<KeycloakGroup> CreateGroupAsync(string name, string? parentPath = null, CancellationToken cancellationToken = default)
    {
        CreatedGroups.Add((name, parentPath));
        var path = parentPath is null ? $"/{name}" : $"{parentPath}/{name}";
        return Task.FromResult(new KeycloakGroup(Guid.NewGuid().ToString(), name, path));
    }

    public Task DeleteGroupAsync(string groupId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task AssignClientRolesToGroupAsync(string groupId, string appClientId, IReadOnlyCollection<string> roleNames, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task AddUserToGroupAsync(string userId, string groupId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RemoveUserFromGroupAsync(string userId, string groupId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<IReadOnlyList<KeycloakGroupMember>> GetGroupMembersAsync(string groupId, CancellationToken cancellationToken = default)
        => Task.FromResult(Members.TryGetValue(groupId, out var members) ? members : []);

    public Task<IReadOnlyList<string>> GetEffectiveClientRolesAsync(string appClientId, string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(EffectiveRoles.TryGetValue($"{appClientId}:{userId}", out var roles) ? roles : []);

    public List<(string Name, IReadOnlyDictionary<string, IReadOnlyList<string>>? Attributes)> CreatedRoles { get; } = [];

    /// <summary>Keyed userId -> canned result for GetUserRolesAsync.</summary>
    public Dictionary<string, IReadOnlyList<KeycloakRole>> UserRoles { get; } = [];

    public Task<KeycloakRole> CreateCompositeRoleAsync(
        string name, IReadOnlyDictionary<string, IReadOnlyList<string>>? attributes = null, CancellationToken cancellationToken = default)
    {
        CreatedRoles.Add((name, attributes));
        var role = new KeycloakRole(Guid.NewGuid().ToString(), name, attributes);
        CustomRoles[role.Id] = role;
        return Task.FromResult(role);
    }

    public Task DeleteRoleAsync(string roleId, CancellationToken cancellationToken = default)
    {
        CustomRoles.Remove(roleId);
        return Task.CompletedTask;
    }

    public Task AssignClientRolesToRoleAsync(string roleId, string appClientId, IReadOnlyCollection<string> roleNames, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task AssignRoleToUserAsync(string userId, string roleId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RemoveRoleFromUserAsync(string userId, string roleId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<IReadOnlyList<KeycloakRole>> GetUserRolesAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(UserRoles.TryGetValue(userId, out var roles) ? roles : []);

    /// <summary>Keyed roleId -> canned KeycloakRole for GetCustomRoleAsync; also the backing store GetCustomRolesAsync lists.</summary>
    public Dictionary<string, KeycloakRole> CustomRoles { get; } = [];

    public Task<IReadOnlyList<KeycloakRole>> GetCustomRolesAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<KeycloakRole>>([.. CustomRoles.Values]);

    public Task<KeycloakRole> GetCustomRoleAsync(string roleId, CancellationToken cancellationToken = default)
        => Task.FromResult(CustomRoles.TryGetValue(roleId, out var role)
            ? role
            : throw new InvalidOperationException($"Role {roleId} not found."));

    /// <summary>Keyed userId -> canned result for GetUserGroupsAsync.</summary>
    public Dictionary<string, IReadOnlyList<KeycloakGroup>> UserGroups { get; } = [];

    public Task<IReadOnlyList<KeycloakGroup>> GetUserGroupsAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(UserGroups.TryGetValue(userId, out var groups) ? groups : []);

    /// <summary>Keyed "{roleId}:{appClientId}" -> canned result for GetRoleClientRolesAsync.</summary>
    public Dictionary<string, IReadOnlyList<string>> RoleClientRoles { get; } = [];

    public Task<IReadOnlyList<string>> GetRoleClientRolesAsync(string roleId, string appClientId, CancellationToken cancellationToken = default)
        => Task.FromResult(RoleClientRoles.TryGetValue($"{roleId}:{appClientId}", out var roles) ? roles : []);

    /// <summary>Keyed userId -> base role. Unlisted users read as Client, matching the real client's fail-closed default.</summary>
    public Dictionary<string, BaseRole> UserBaseRoles { get; } = [];

    public Task<BaseRole> GetUserBaseRoleAsync(string userId, CancellationToken cancellationToken = default)
        => Task.FromResult(UserBaseRoles.TryGetValue(userId, out var role) ? role : BaseRole.Client);

    /// <summary>Keyed roleId -> current holders.</summary>
    public Dictionary<string, IReadOnlyList<KeycloakGroupMember>> RoleMembers { get; } = [];

    public Task<IReadOnlyList<KeycloakGroupMember>> GetRoleMembersAsync(string roleId, CancellationToken cancellationToken = default)
        => Task.FromResult(RoleMembers.TryGetValue(roleId, out var members) ? members : []);
}
