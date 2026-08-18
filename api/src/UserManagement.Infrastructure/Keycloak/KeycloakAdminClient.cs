using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using UserManagement.Domain.Groups;

namespace UserManagement.Infrastructure.Keycloak;

public sealed class KeycloakAdminClient : IKeycloakAdminClient
{
    private readonly HttpClient _http;
    private readonly KeycloakOptions _options;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private readonly Dictionary<string, string> _clientIdCache = new();

    private string? _accessToken;
    private DateTimeOffset _tokenExpiresAt = DateTimeOffset.MinValue;

    public KeycloakAdminClient(HttpClient http, IOptions<KeycloakOptions> options)
    {
        _http = http;
        _options = options.Value;
        _http.BaseAddress ??= new Uri(_options.BaseUrl);
    }

    public async Task<IReadOnlyList<KeycloakGroup>> GetGroupsAsync(string appClientId, CancellationToken cancellationToken = default)
    {
        var kcClientId = await ResolveClientUuidAsync(appClientId, cancellationToken);

        var flattened = await FetchAllGroupsAsync(cancellationToken);

        var result = new List<KeycloakGroup>();
        foreach (var group in flattened)
        {
            var roles = await SendAsync<List<RoleRepresentation>>(
                HttpMethod.Get,
                $"admin/realms/{_options.Realm}/groups/{group.Id}/role-mappings/clients/{kcClientId}",
                cancellationToken: cancellationToken) ?? [];

            if (roles.Count > 0)
            {
                result.Add(new KeycloakGroup(group.Id!, group.Name!, group.Path!));
            }
        }

        return result;
    }

    public async Task<KeycloakGroup> CreateGroupAsync(string name, string? parentPath = null, CancellationToken cancellationToken = default)
    {
        var createPath = parentPath is null
            ? $"admin/realms/{_options.Realm}/groups"
            : $"admin/realms/{_options.Realm}/groups/{await EnsureGroupPathAsync(parentPath, cancellationToken)}/children";

        using var response = await SendRawAsync(
            HttpMethod.Post, createPath, new GroupRepresentation { Name = name }, cancellationToken);

        response.EnsureSuccessStatusCode();

        var location = response.Headers.Location
            ?? throw new InvalidOperationException("Keycloak did not return a Location header for the created group.");
        var groupId = location.Segments[^1];

        var created = await SendAsync<GroupRepresentation>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/groups/{groupId}", cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Group {groupId} was created but could not be re-read.");

        return new KeycloakGroup(created.Id!, created.Name!, created.Path!);
    }

    /// <summary>Walks a "/a/b/c" path, creating any missing group at each level, and returns the leaf group's id.</summary>
    private async Task<string> EnsureGroupPathAsync(string path, CancellationToken cancellationToken)
    {
        var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        string? parentId = null;
        var currentPath = "";
        foreach (var segment in segments)
        {
            currentPath += $"/{segment}";

            using var lookupResponse = await SendRawAsync(
                HttpMethod.Get, $"admin/realms/{_options.Realm}/group-by-path{currentPath}", body: null, cancellationToken);

            if (lookupResponse.StatusCode != System.Net.HttpStatusCode.NotFound)
            {
                lookupResponse.EnsureSuccessStatusCode();
                var existing = await lookupResponse.Content.ReadFromJsonAsync<GroupRepresentation>(cancellationToken: cancellationToken);
                parentId = existing!.Id;
                continue;
            }

            var createPath = parentId is null
                ? $"admin/realms/{_options.Realm}/groups"
                : $"admin/realms/{_options.Realm}/groups/{parentId}/children";

            using var response = await SendRawAsync(
                HttpMethod.Post, createPath, new GroupRepresentation { Name = segment }, cancellationToken);
            response.EnsureSuccessStatusCode();

            parentId = response.Headers.Location!.Segments[^1];
        }

        return parentId!;
    }

    public async Task DeleteGroupAsync(string groupId, CancellationToken cancellationToken = default)
    {
        using var response = await SendRawAsync(
            HttpMethod.Delete, $"admin/realms/{_options.Realm}/groups/{groupId}", body: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task AssignClientRolesToGroupAsync(
        string groupId, string appClientId, IReadOnlyCollection<string> roleNames, CancellationToken cancellationToken = default)
    {
        var kcClientId = await ResolveClientUuidAsync(appClientId, cancellationToken);

        var existing = await SendAsync<List<RoleRepresentation>>(
            HttpMethod.Get,
            $"admin/realms/{_options.Realm}/groups/{groupId}/role-mappings/clients/{kcClientId}",
            cancellationToken: cancellationToken) ?? [];

        var toRemoveNames = existing.Select(r => r.Name).Except(roleNames).ToList();
        if (toRemoveNames.Count > 0)
        {
            var toRemove = existing.Where(r => toRemoveNames.Contains(r.Name)).ToList();
            using var removeResponse = await SendRawAsync(
                HttpMethod.Delete,
                $"admin/realms/{_options.Realm}/groups/{groupId}/role-mappings/clients/{kcClientId}",
                toRemove, cancellationToken);
            removeResponse.EnsureSuccessStatusCode();
        }

        var toAddNames = roleNames.Except(existing.Select(r => r.Name)).ToList();
        if (toAddNames.Count > 0)
        {
            var available = await SendAsync<List<RoleRepresentation>>(
                HttpMethod.Get, $"admin/realms/{_options.Realm}/clients/{kcClientId}/roles", cancellationToken: cancellationToken)
                ?? [];

            var toAdd = available.Where(r => toAddNames.Contains(r.Name)).ToList();
            var missing = toAddNames.Except(toAdd.Select(r => r.Name)).ToList();
            if (missing.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Client '{appClientId}' has no role(s) named: {string.Join(", ", missing)}.");
            }

            using var addResponse = await SendRawAsync(
                HttpMethod.Post,
                $"admin/realms/{_options.Realm}/groups/{groupId}/role-mappings/clients/{kcClientId}",
                toAdd, cancellationToken);
            addResponse.EnsureSuccessStatusCode();
        }
    }

    public async Task AddUserToGroupAsync(string userId, string groupId, CancellationToken cancellationToken = default)
    {
        using var response = await SendRawAsync(
            HttpMethod.Put, $"admin/realms/{_options.Realm}/users/{userId}/groups/{groupId}", body: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task RemoveUserFromGroupAsync(string userId, string groupId, CancellationToken cancellationToken = default)
    {
        using var response = await SendRawAsync(
            HttpMethod.Delete, $"admin/realms/{_options.Realm}/users/{userId}/groups/{groupId}", body: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<KeycloakGroupMember>> GetGroupMembersAsync(string groupId, CancellationToken cancellationToken = default)
    {
        var members = await SendAsync<List<UserRepresentation>>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/groups/{groupId}/members", cancellationToken: cancellationToken)
            ?? [];

        return [.. members.Select(m => new KeycloakGroupMember(m.Id!, m.Username!))];
    }

    public async Task<IReadOnlyList<string>> GetEffectiveClientRolesAsync(
        string appClientId, string userId, CancellationToken cancellationToken = default)
    {
        var kcClientId = await ResolveClientUuidAsync(appClientId, cancellationToken);

        var direct = await SendAsync<List<RoleRepresentation>>(
            HttpMethod.Get,
            $"admin/realms/{_options.Realm}/users/{userId}/role-mappings/clients/{kcClientId}/composite",
            cancellationToken: cancellationToken) ?? [];

        var groups = await GetUserGroupsAsync(userId, cancellationToken);

        var roleNames = new HashSet<string>(direct.Select(r => r.Name!));
        foreach (var group in groups)
        {
            var groupRoles = await SendAsync<List<RoleRepresentation>>(
                HttpMethod.Get,
                $"admin/realms/{_options.Realm}/groups/{group.Id}/role-mappings/clients/{kcClientId}",
                cancellationToken: cancellationToken) ?? [];

            foreach (var role in groupRoles)
            {
                roleNames.Add(role.Name!);
            }
        }

        return [.. roleNames];
    }

    public async Task<KeycloakRole> CreateCompositeRoleAsync(
        string name, IReadOnlyDictionary<string, IReadOnlyList<string>>? attributes = null, CancellationToken cancellationToken = default)
    {
        using var response = await SendRawAsync(
            HttpMethod.Post, $"admin/realms/{_options.Realm}/roles",
            new RoleRepresentation { Name = name, Composite = true, Attributes = attributes }, cancellationToken);
        response.EnsureSuccessStatusCode();

        var created = await SendAsync<RoleRepresentation>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/roles/{Uri.EscapeDataString(name)}", cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Role '{name}' was created but could not be re-read.");

        return new KeycloakRole(created.Id!, created.Name!, created.Attributes);
    }

    public async Task DeleteRoleAsync(string roleId, CancellationToken cancellationToken = default)
    {
        using var response = await SendRawAsync(
            HttpMethod.Delete, $"admin/realms/{_options.Realm}/roles-by-id/{roleId}", body: null, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task AssignClientRolesToRoleAsync(
        string roleId, string appClientId, IReadOnlyCollection<string> roleNames, CancellationToken cancellationToken = default)
    {
        var kcClientId = await ResolveClientUuidAsync(appClientId, cancellationToken);

        var existing = await SendAsync<List<RoleRepresentation>>(
            HttpMethod.Get,
            $"admin/realms/{_options.Realm}/roles-by-id/{roleId}/composites/clients/{kcClientId}",
            cancellationToken: cancellationToken) ?? [];

        var toRemoveNames = existing.Select(r => r.Name).Except(roleNames).ToList();
        if (toRemoveNames.Count > 0)
        {
            var toRemove = existing.Where(r => toRemoveNames.Contains(r.Name)).ToList();
            using var removeResponse = await SendRawAsync(
                HttpMethod.Delete, $"admin/realms/{_options.Realm}/roles-by-id/{roleId}/composites", toRemove, cancellationToken);
            removeResponse.EnsureSuccessStatusCode();
        }

        var toAddNames = roleNames.Except(existing.Select(r => r.Name)).ToList();
        if (toAddNames.Count > 0)
        {
            var available = await SendAsync<List<RoleRepresentation>>(
                HttpMethod.Get, $"admin/realms/{_options.Realm}/clients/{kcClientId}/roles", cancellationToken: cancellationToken)
                ?? [];

            var toAdd = available.Where(r => toAddNames.Contains(r.Name)).ToList();
            var missing = toAddNames.Except(toAdd.Select(r => r.Name)).ToList();
            if (missing.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Client '{appClientId}' has no role(s) named: {string.Join(", ", missing)}.");
            }

            using var addResponse = await SendRawAsync(
                HttpMethod.Post, $"admin/realms/{_options.Realm}/roles-by-id/{roleId}/composites", toAdd, cancellationToken);
            addResponse.EnsureSuccessStatusCode();
        }
    }

    public async Task AssignRoleToUserAsync(string userId, string roleId, CancellationToken cancellationToken = default)
    {
        var role = await SendAsync<RoleRepresentation>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/roles-by-id/{roleId}", cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Role {roleId} not found.");

        using var response = await SendRawAsync(
            HttpMethod.Post, $"admin/realms/{_options.Realm}/users/{userId}/role-mappings/realm", new[] { role }, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task RemoveRoleFromUserAsync(string userId, string roleId, CancellationToken cancellationToken = default)
    {
        var role = await SendAsync<RoleRepresentation>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/roles-by-id/{roleId}", cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Role {roleId} not found.");

        using var response = await SendRawAsync(
            HttpMethod.Delete, $"admin/realms/{_options.Realm}/users/{userId}/role-mappings/realm", new[] { role }, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<KeycloakRole>> GetUserRolesAsync(string userId, CancellationToken cancellationToken = default)
    {
        var roles = await SendAsync<List<RoleRepresentation>>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/users/{userId}/role-mappings/realm", cancellationToken: cancellationToken)
            ?? [];

        return [.. roles.Select(r => new KeycloakRole(r.Id!, r.Name!))];
    }

    public async Task<BaseRole> GetUserBaseRoleAsync(string userId, CancellationToken cancellationToken = default)
    {
        var roles = await SendAsync<List<RoleRepresentation>>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/users/{userId}/role-mappings/realm/composite",
            cancellationToken: cancellationToken) ?? [];

        var names = roles.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);

        // Highest wins if a user somehow holds more than one; absence means Client (fail closed).
        if (names.Contains(nameof(BaseRole.OperationAdmin)))
        {
            return BaseRole.OperationAdmin;
        }

        return names.Contains(nameof(BaseRole.ClientAdmin)) ? BaseRole.ClientAdmin : BaseRole.Client;
    }

    public async Task<IReadOnlyList<KeycloakGroupMember>> GetRoleMembersAsync(
        string roleId, CancellationToken cancellationToken = default)
    {
        // Keycloak's holders endpoint is keyed by role *name*, so resolve the id first.
        var role = await SendAsync<RoleRepresentation>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/roles-by-id/{roleId}", cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"No Keycloak role with id '{roleId}'.");

        var members = await SendAsync<List<UserRepresentation>>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/roles/{Uri.EscapeDataString(role.Name!)}/users",
            cancellationToken: cancellationToken) ?? [];

        return [.. members.Select(m => new KeycloakGroupMember(m.Id!, m.Username!))];
    }

    public async Task<IReadOnlyList<KeycloakRole>> GetCustomRolesAsync(CancellationToken cancellationToken = default)
    {
        var roles = await SendAsync<List<RoleRepresentation>>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/roles", cancellationToken: cancellationToken) ?? [];

        return [.. roles
            .Where(r => r.Attributes is { } attrs && attrs.ContainsKey("scope"))
            .Select(r => new KeycloakRole(r.Id!, r.Name!, r.Attributes))];
    }

    public async Task<KeycloakRole> GetCustomRoleAsync(string roleId, CancellationToken cancellationToken = default)
    {
        var role = await SendAsync<RoleRepresentation>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/roles-by-id/{roleId}", cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Role {roleId} not found.");

        return new KeycloakRole(role.Id!, role.Name!, role.Attributes);
    }

    public async Task<IReadOnlyList<KeycloakGroup>> GetUserGroupsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var groups = await SendAsync<List<GroupRepresentation>>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/users/{userId}/groups", cancellationToken: cancellationToken)
            ?? [];

        return [.. groups.Select(g => new KeycloakGroup(g.Id!, g.Name!, g.Path!))];
    }

    public async Task<IReadOnlyList<string>> GetRoleClientRolesAsync(
        string roleId, string appClientId, CancellationToken cancellationToken = default)
    {
        var kcClientId = await ResolveClientUuidAsync(appClientId, cancellationToken);

        var roles = await SendAsync<List<RoleRepresentation>>(
            HttpMethod.Get,
            $"admin/realms/{_options.Realm}/roles-by-id/{roleId}/composites/clients/{kcClientId}",
            cancellationToken: cancellationToken) ?? [];

        return [.. roles.Select(r => r.Name!)];
    }

    private async Task<string> ResolveClientUuidAsync(string clientId, CancellationToken cancellationToken)
    {
        if (_clientIdCache.TryGetValue(clientId, out var cached))
        {
            return cached;
        }

        var matches = await SendAsync<List<ClientRepresentation>>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/clients?clientId={Uri.EscapeDataString(clientId)}",
            cancellationToken: cancellationToken) ?? [];

        var match = matches.FirstOrDefault()
            ?? throw new InvalidOperationException($"No Keycloak client registered with clientId '{clientId}'.");

        _clientIdCache[clientId] = match.Id!;
        return match.Id!;
    }

    /// <summary>
    /// Recursively collects every group in the realm. Keycloak's <c>/groups</c> endpoint no
    /// longer nests <c>subGroups</c> in the response (changed for scalability in newer server
    /// versions) — falls back to <c>/groups/{id}/children</c> per group when that's the case, so
    /// this stays correct against Keycloak 26 without breaking older servers that still nest.
    /// </summary>
    private async Task<List<GroupRepresentation>> FetchAllGroupsAsync(CancellationToken cancellationToken)
    {
        var topLevel = await SendAsync<List<GroupRepresentation>>(
            HttpMethod.Get, $"admin/realms/{_options.Realm}/groups?briefRepresentation=false", cancellationToken: cancellationToken)
            ?? [];

        var all = new List<GroupRepresentation>();
        foreach (var group in topLevel)
        {
            all.Add(group);
            await CollectChildrenAsync(group, all, cancellationToken);
        }

        return all;
    }

    private async Task CollectChildrenAsync(GroupRepresentation parent, List<GroupRepresentation> into, CancellationToken cancellationToken)
    {
        var children = parent.SubGroups is { Count: > 0 }
            ? parent.SubGroups
            : await SendAsync<List<GroupRepresentation>>(
                HttpMethod.Get, $"admin/realms/{_options.Realm}/groups/{parent.Id}/children?briefRepresentation=false",
                cancellationToken: cancellationToken) ?? [];

        foreach (var child in children)
        {
            into.Add(child);
            await CollectChildrenAsync(child, into, cancellationToken);
        }
    }

    private async Task<T?> SendAsync<T>(HttpMethod method, string path, object? body = null, CancellationToken cancellationToken = default)
    {
        using var response = await SendRawAsync(method, path, body, cancellationToken);
        response.EnsureSuccessStatusCode();

        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return default;
        }

        return await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken);
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        var token = await GetAccessTokenAsync(cancellationToken);

        using var request = new HttpRequestMessage(method, path)
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }
        };

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _http.SendAsync(request, cancellationToken);
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (_accessToken is not null && DateTimeOffset.UtcNow < _tokenExpiresAt)
        {
            return _accessToken;
        }

        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_accessToken is not null && DateTimeOffset.UtcNow < _tokenExpiresAt)
            {
                return _accessToken;
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Post, $"realms/{_options.Realm}/protocol/openid-connect/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = _options.AdminClientId,
                    ["client_secret"] = _options.AdminClientSecret,
                })
            };

            using var response = await _http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("Keycloak token endpoint returned an empty response.");

            _accessToken = token.AccessToken;
            // Refresh a little early to avoid racing the server's own expiry.
            _tokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(token.ExpiresIn - 10, 5));
            return _accessToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private sealed class TokenResponse
    {
        [JsonPropertyName("access_token")]
        public required string AccessToken { get; init; }

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; init; }
    }

    private sealed class ClientRepresentation
    {
        public string? Id { get; init; }
        public string? ClientId { get; init; }
    }

    private sealed class GroupRepresentation
    {
        public string? Id { get; init; }
        public string? Name { get; init; }
        public string? Path { get; init; }
        public List<GroupRepresentation>? SubGroups { get; init; }
    }

    private sealed class RoleRepresentation
    {
        public string? Id { get; init; }
        public required string Name { get; init; }
        public bool? Composite { get; init; }
        public IReadOnlyDictionary<string, IReadOnlyList<string>>? Attributes { get; init; }
    }

    private sealed class UserRepresentation
    {
        public string? Id { get; init; }
        public string? Username { get; init; }
    }
}
