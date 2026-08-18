namespace UserManagement.Infrastructure.Keycloak;

/// <summary>A Keycloak group as seen through the Admin REST API.</summary>
public sealed record KeycloakGroup(string Id, string Name, string Path);
