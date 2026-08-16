namespace UserManagement.Domain.Roles;

public enum CustomRoleScopeKind
{
    /// <summary>Org-wide. Creatable only by Operation Admin.</summary>
    Global,

    /// <summary>Tied to one client/tenant. Creatable by Operation Admin or that client's Client Admin.</summary>
    Client,
}

/// <summary>
/// A custom role's tenant scope. Unlike <see cref="UserManagement.Domain.Groups.GroupScope"/>, Keycloak
/// roles aren't tree-structured, so scope is carried as a role attribute rather than a path — this type
/// only models the decision, not the Keycloak representation.
/// </summary>
public sealed record CustomRoleScope
{
    public CustomRoleScopeKind Kind { get; }
    public string? ClientId { get; }

    private CustomRoleScope(CustomRoleScopeKind kind, string? clientId)
    {
        Kind = kind;
        ClientId = clientId;
    }

    public static CustomRoleScope Global() => new(CustomRoleScopeKind.Global, null);

    public static CustomRoleScope ForClient(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new ArgumentException("Client-scoped custom roles require a non-empty client id.", nameof(clientId));
        }

        return new CustomRoleScope(CustomRoleScopeKind.Client, clientId);
    }

    /// <summary>"global" or "client:{clientId}" — stored as the role's "scope" attribute value.</summary>
    public string ToAttributeValue() => Kind switch
    {
        CustomRoleScopeKind.Global => "global",
        CustomRoleScopeKind.Client => $"client:{ClientId}",
        _ => throw new InvalidOperationException($"Unknown custom role scope kind: {Kind}."),
    };

    public static CustomRoleScope FromAttributeValue(string value)
    {
        if (value == "global")
        {
            return Global();
        }

        if (value.StartsWith("client:", StringComparison.Ordinal))
        {
            return ForClient(value["client:".Length..]);
        }

        throw new ArgumentException($"Custom role scope attribute '{value}' doesn't follow the global/client:{{id}} convention.", nameof(value));
    }
}
