using Microsoft.AspNetCore.Mvc;
using UserManagement.Api.Dtos;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Controllers;

/// <summary>
/// Combined audit view for one user's access to one app: groups they belong to (that grant this
/// app's roles) + custom roles they hold (that grant this app's roles) + the resulting effective
/// client-role union (story 7, 26). Admin-only — <c>ActingUserMiddleware</c> already 401s without
/// X-Role since this route doesn't contain "/effective-roles", unlike the client-service endpoint.
/// No per-role gate beyond that, matching the existing unrestricted-read precedent of
/// GroupsController/CustomRolesController's list endpoints.
/// </summary>
[ApiController]
[Route("apps/{appClientId}/users/{userId}/access")]
public sealed class UserAccessController(IKeycloakAdminClient keycloak) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<UserAccessResponse>> Get(string appClientId, string userId, CancellationToken cancellationToken)
    {
        var appGroups = await keycloak.GetGroupsAsync(appClientId, cancellationToken);
        var userGroups = await keycloak.GetUserGroupsAsync(userId, cancellationToken);
        var groups = userGroups
            .Where(g => appGroups.Any(ag => ag.Id == g.Id))
            .Select(g => new UserAccessGroupSummary(g.Id, g.Name, g.Path))
            .ToList();

        var userRoles = await keycloak.GetUserRolesAsync(userId, cancellationToken);
        var customRoles = new List<UserAccessCustomRoleSummary>();
        foreach (var role in userRoles)
        {
            var appRoles = await keycloak.GetRoleClientRolesAsync(role.Id, appClientId, cancellationToken);
            if (appRoles.Count > 0)
            {
                customRoles.Add(new UserAccessCustomRoleSummary(role.Id, role.Name));
            }
        }

        var effective = await keycloak.GetEffectiveClientRolesAsync(appClientId, userId, cancellationToken);

        return Ok(new UserAccessResponse(groups, customRoles, effective));
    }
}
