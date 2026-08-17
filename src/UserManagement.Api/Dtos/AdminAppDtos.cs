namespace UserManagement.Api.Dtos;

/// <summary>This admin app's own Keycloak client id and its permission catalog, so the custom-role UI can offer permission checkboxes without hardcoding either.</summary>
public sealed record AdminAppPermissionsResponse(string ClientId, IReadOnlyList<string> Permissions);
