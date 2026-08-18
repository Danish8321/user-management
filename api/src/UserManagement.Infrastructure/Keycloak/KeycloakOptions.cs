namespace UserManagement.Infrastructure.Keycloak;

/// <summary>
/// Connection and service-account credentials for the Keycloak Admin REST API.
/// Bound from the "Keycloak" configuration section.
/// </summary>
public sealed class KeycloakOptions
{
    public const string SectionName = "Keycloak";

    /// <summary>Base URL of the Keycloak server, e.g. https://idp.example.com.</summary>
    public required string BaseUrl { get; init; }

    /// <summary>Realm holding both the admin service account and the managed apps/groups/users.</summary>
    public required string Realm { get; init; }

    /// <summary>Client ID of the confidential client used for service-account (client-credentials) auth.</summary>
    public required string AdminClientId { get; init; }

    /// <summary>Client secret for <see cref="AdminClientId"/>.</summary>
    public required string AdminClientSecret { get; init; }

    /// <summary>
    /// Client ID of *this* admin app's own Keycloak client, whose client-roles are the permission
    /// catalog in <see cref="UserManagement.Domain.Roles.AdminAppPermissions"/>. Distinct from
    /// <see cref="AdminClientId"/>, which is the service account this app authenticates *as*.
    /// </summary>
    public string AdminAppClientId { get; init; } = "user-management-app";
}
