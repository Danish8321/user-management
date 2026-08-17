using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UserManagement.Api.Dtos;
using UserManagement.Domain.Roles;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Controllers;

/// <summary>Exposes this admin app's own Keycloak client id and permission catalog, so the custom-role UI can offer permission checkboxes without hardcoding either.</summary>
[ApiController]
[Route("admin-app")]
public sealed class AdminAppController(IOptions<KeycloakOptions> keycloakOptions) : ControllerBase
{
    [HttpGet("permissions")]
    public ActionResult<AdminAppPermissionsResponse> Permissions()
        => Ok(new AdminAppPermissionsResponse(keycloakOptions.Value.AdminAppClientId, AdminAppPermissions.All));
}
