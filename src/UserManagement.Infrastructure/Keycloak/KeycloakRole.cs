namespace UserManagement.Infrastructure.Keycloak;

/// <summary>A Keycloak realm role (used here as a custom role) as seen through the Admin REST API.</summary>
public sealed record KeycloakRole(string Id, string Name, IReadOnlyDictionary<string, IReadOnlyList<string>>? Attributes = null);
