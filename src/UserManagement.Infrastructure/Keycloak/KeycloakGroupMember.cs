namespace UserManagement.Infrastructure.Keycloak;

/// <summary>A user's membership in a group, as seen through the Admin REST API.</summary>
public sealed record KeycloakGroupMember(string UserId, string Username);
