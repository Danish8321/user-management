using Microsoft.AspNetCore.Mvc;
using UserManagement.Api.Auth;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Controllers;

/// <summary>
/// Read-only endpoint for a consuming app's own backend to fetch a user's effective roles.
/// Isolated per calling app: a caller may only ever request its own app's roles (task 9's E2E
/// tests exercise this isolation against a real Keycloak, not just this controller).
/// </summary>
[ApiController]
[Route("apps/{appClientId}/users/{userId}/effective-roles")]
public sealed class EffectiveRolesController(IActingUserAccessor actingUser, IKeycloakAdminClient keycloak) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<string>>> Get(string appClientId, string userId, CancellationToken cancellationToken)
    {
        if (actingUser.Current.ClientId != appClientId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { reason = "Caller may only request its own app's effective roles." });
        }

        var roles = await keycloak.GetEffectiveClientRolesAsync(appClientId, userId, cancellationToken);
        return Ok(roles);
    }
}
