using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UserManagement.Api.Auth;
using UserManagement.Api.Dtos;
using UserManagement.Domain.Audit;
using UserManagement.Domain.Roles;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Controllers;

/// <summary>
/// CRUD + per-user assignment for custom roles (issue 001 stories 21-26). Unlike groups, list is
/// not filtered per consuming app — a custom role's consuming-app feature grant is assigned after
/// creation (task 5's combined effective-access view resolves per-app visibility).
/// </summary>
[ApiController]
[Route("custom-roles")]
public sealed class CustomRolesController(
    IActingUserAccessor actingUser,
    IKeycloakAdminClient keycloak,
    IAuditLogger audit,
    IOptions<KeycloakOptions> keycloakOptions) : ControllerBase
{
    private string AdminAppClientId => keycloakOptions.Value.AdminAppClientId;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CustomRoleResponse>>> List(CancellationToken cancellationToken)
    {
        var roles = await keycloak.GetCustomRolesAsync(cancellationToken);
        return Ok(roles.Select(ToResponse).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<CustomRoleResponse>> Create(
        [FromBody] CreateCustomRoleRequest request, CancellationToken cancellationToken)
    {
        var scope = request.ClientId is null ? CustomRoleScope.Global() : CustomRoleScope.ForClient(request.ClientId);

        try
        {
            CustomRoleService.EnsureCanManageRoleDefinition(actingUser.Current.Role, actingUser.Current.ClientId, scope);
        }
        catch (CustomRoleAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        var attributes = new Dictionary<string, IReadOnlyList<string>> { ["scope"] = [scope.ToAttributeValue()] };
        var created = await keycloak.CreateCompositeRoleAsync(request.Name, attributes, cancellationToken);

        await LogAsync("CreateCustomRole", created.Id, after: created, cancellationToken: cancellationToken);

        return Ok(ToResponse(created));
    }

    [HttpDelete("{roleId}")]
    public async Task<ActionResult> Delete(string roleId, CancellationToken cancellationToken)
    {
        var role = await keycloak.GetCustomRoleAsync(roleId, cancellationToken);
        var scope = ScopeOf(role);

        try
        {
            CustomRoleService.EnsureCanManageRoleDefinition(actingUser.Current.Role, actingUser.Current.ClientId, scope);
        }
        catch (CustomRoleAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        await keycloak.DeleteRoleAsync(roleId, cancellationToken);
        await LogAsync("DeleteCustomRole", roleId, before: role, cancellationToken: cancellationToken);

        return NoContent();
    }

    [HttpPut("{roleId}/apps/{appClientId}/features")]
    public async Task<ActionResult> AssignFeatures(
        string roleId, string appClientId, [FromBody] AssignRoleFeaturesRequest request, CancellationToken cancellationToken)
    {
        var role = await keycloak.GetCustomRoleAsync(roleId, cancellationToken);
        var scope = ScopeOf(role);

        try
        {
            CustomRoleService.EnsureCanManageRoleDefinition(actingUser.Current.Role, actingUser.Current.ClientId, scope);
        }
        catch (CustomRoleAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        if (appClientId == AdminAppClientId)
        {
            // Widening a role's admin permissions escalates everyone already holding it, so the
            // ceiling is re-checked against every current holder — not only at assignment time.
            foreach (var holder in await keycloak.GetRoleMembersAsync(roleId, cancellationToken))
            {
                var holderBaseRole = await keycloak.GetUserBaseRoleAsync(holder.UserId, cancellationToken);

                try
                {
                    CustomRoleService.EnsureNoBaseRoleEscalation(
                        request.Features, AdminAppPermissions.AllowedFor(holderBaseRole));
                }
                catch (BaseRoleEscalationException ex)
                {
                    return Denied($"{ex.Message} Held by '{holder.Username}' ({holderBaseRole}).");
                }
            }
        }

        await keycloak.AssignClientRolesToRoleAsync(roleId, appClientId, request.Features, cancellationToken);
        await LogAsync("AssignRoleFeatures", roleId, after: request, cancellationToken: cancellationToken);

        return NoContent();
    }

    [HttpPost("{roleId}/assignments")]
    public async Task<ActionResult> AssignToUser(
        string roleId, [FromBody] AssignRoleToUserRequest request, CancellationToken cancellationToken)
    {
        var role = await keycloak.GetCustomRoleAsync(roleId, cancellationToken);
        var scope = ScopeOf(role);

        try
        {
            CustomRoleService.EnsureCanAssignRole(actingUser.Current.Role, actingUser.Current.ClientId, scope, request.ClientId);
        }
        catch (CustomRoleAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        var adminPermissions = await keycloak.GetRoleClientRolesAsync(roleId, AdminAppClientId, cancellationToken);
        if (adminPermissions.Count > 0)
        {
            // The assignee's ceiling is read from Keycloak, never taken from the request: a
            // caller-supplied ceiling would be a forgeable one (ticket 006).
            var assigneeBaseRole = await keycloak.GetUserBaseRoleAsync(request.UserId, cancellationToken);

            try
            {
                CustomRoleService.EnsureNoBaseRoleEscalation(
                    adminPermissions, AdminAppPermissions.AllowedFor(assigneeBaseRole));
            }
            catch (BaseRoleEscalationException ex)
            {
                return Denied(ex.Message);
            }
        }

        await keycloak.AssignRoleToUserAsync(request.UserId, roleId, cancellationToken);
        await LogAsync("AssignCustomRole", roleId, after: request, cancellationToken: cancellationToken);

        return NoContent();
    }

    [HttpDelete("{roleId}/assignments/{userId}")]
    public async Task<ActionResult> UnassignFromUser(
        string roleId, string userId, [FromQuery] string userClientId, CancellationToken cancellationToken)
    {
        var role = await keycloak.GetCustomRoleAsync(roleId, cancellationToken);
        var scope = ScopeOf(role);

        try
        {
            CustomRoleService.EnsureCanAssignRole(actingUser.Current.Role, actingUser.Current.ClientId, scope, userClientId);
        }
        catch (CustomRoleAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        await keycloak.RemoveRoleFromUserAsync(userId, roleId, cancellationToken);
        await LogAsync("UnassignCustomRole", roleId, before: new { userId, userClientId }, cancellationToken: cancellationToken);

        return NoContent();
    }

    private static CustomRoleScope ScopeOf(KeycloakRole role)
    {
        var value = role.Attributes is { } attrs && attrs.TryGetValue("scope", out var values) ? values.FirstOrDefault() : null;
        return value is null
            ? throw new InvalidOperationException($"Role '{role.Name}' has no scope attribute.")
            : CustomRoleScope.FromAttributeValue(value);
    }

    private static CustomRoleResponse ToResponse(KeycloakRole role)
    {
        var scope = ScopeOf(role);
        return new CustomRoleResponse(role.Id, role.Name, scope.Kind == CustomRoleScopeKind.Global ? null : scope.ClientId);
    }

    /// <summary>ASP.NET's default 403 challenge needs an auth handler; a plain 403 with a body is enough for this stub-auth slice.</summary>
    private ActionResult Denied(string reason) => StatusCode(StatusCodes.Status403Forbidden, new { reason });

    private Task LogAsync(string action, string target, object? before = null, object? after = null, CancellationToken cancellationToken = default)
        => audit.LogAsync(new AuditEvent
        {
            Actor = $"{actingUser.Current.Role}:{actingUser.Current.ClientId ?? "-"}",
            Target = target,
            Action = action,
            Before = before is null ? null : JsonSerializer.Serialize(before),
            After = after is null ? null : JsonSerializer.Serialize(after),
            Timestamp = DateTimeOffset.UtcNow,
            ClientId = actingUser.Current.ClientId,
        }, cancellationToken);
}
