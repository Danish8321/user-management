namespace UserManagement.Domain.Groups;

public enum GroupScopeKind
{
    /// <summary>Usable across all clients. Creatable only by Operation Admin.</summary>
    Global,

    /// <summary>Tied to one client/tenant. Creatable by Operation Admin or that client's Client Admin.</summary>
    Client,
}

/// <summary>
/// A group's tenant scope, expressed via Keycloak's group path convention:
/// "/global/{name}" for Global groups, "/clients/{clientId}/{name}" for Client-scoped ones.
/// </summary>
public sealed record GroupScope
{
    public GroupScopeKind Kind { get; }
    public string? ClientId { get; }

    private GroupScope(GroupScopeKind kind, string? clientId)
    {
        Kind = kind;
        ClientId = clientId;
    }

    public static GroupScope Global() => new(GroupScopeKind.Global, null);

    public static GroupScope ForClient(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new ArgumentException("Client-scoped groups require a non-empty client id.", nameof(clientId));
        }

        return new GroupScope(GroupScopeKind.Client, clientId);
    }

    public string ToPath(string groupName) => Kind switch
    {
        GroupScopeKind.Global => $"/global/{groupName}",
        GroupScopeKind.Client => $"/clients/{ClientId}/{groupName}",
        _ => throw new InvalidOperationException($"Unknown group scope kind: {Kind}."),
    };

    /// <summary>Parses a Keycloak group path back into its scope, per the same convention.</summary>
    public static GroupScope FromPath(string path)
    {
        var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments is ["global", ..])
        {
            return Global();
        }

        if (segments is ["clients", var clientId, ..])
        {
            return ForClient(clientId);
        }

        throw new ArgumentException($"Group path '{path}' doesn't follow the /global/ or /clients/{{id}}/ convention.", nameof(path));
    }
}
