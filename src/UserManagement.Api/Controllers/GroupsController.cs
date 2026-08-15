using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using UserManagement.Api.Auth;
using UserManagement.Api.Dtos;
using UserManagement.Domain.Audit;
using UserManagement.Domain.Groups;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Controllers;

[ApiController]
[Route("apps/{appClientId}/groups")]
public sealed class GroupsController(IActingUserAccessor actingUser, IKeycloakAdminClient keycloak, IAuditLogger audit) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GroupResponse>>> List(string appClientId, CancellationToken cancellationToken)
    {
        var groups = await keycloak.GetGroupsAsync(appClientId, cancellationToken);
        return Ok(groups.Select(g => new GroupResponse(g.Id, g.Name, g.Path)).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<GroupResponse>> Create(
        string appClientId, [FromBody] CreateGroupRequest request, CancellationToken cancellationToken)
    {
        var scope = request.ClientId is null ? GroupScope.Global() : GroupScope.ForClient(request.ClientId);

        try
        {
            GroupService.EnsureCanManageGroupDefinition(actingUser.Current.Role, actingUser.Current.ClientId, scope);
        }
        catch (GroupAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        var parentPath = scope.Kind == GroupScopeKind.Global ? "/global" : $"/clients/{scope.ClientId}";
        var created = await keycloak.CreateGroupAsync(request.Name, parentPath, cancellationToken);

        await LogAsync("CreateGroup", created.Id, after: created, cancellationToken: cancellationToken);

        return Ok(new GroupResponse(created.Id, created.Name, created.Path));
    }

    [HttpDelete("{groupId}")]
    public async Task<ActionResult> Delete(
        string appClientId, string groupId, [FromQuery] string path, CancellationToken cancellationToken)
    {
        var scope = GroupScope.FromPath(path);

        try
        {
            GroupService.EnsureCanManageGroupDefinition(actingUser.Current.Role, actingUser.Current.ClientId, scope);
        }
        catch (GroupAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        await keycloak.DeleteGroupAsync(groupId, cancellationToken);
        await LogAsync("DeleteGroup", groupId, before: new { path }, cancellationToken: cancellationToken);

        return NoContent();
    }

    [HttpPut("{groupId}/features")]
    public async Task<ActionResult> AssignFeatures(
        string appClientId, string groupId, [FromQuery] string path, [FromBody] AssignFeaturesRequest request,
        CancellationToken cancellationToken)
    {
        var scope = GroupScope.FromPath(path);

        try
        {
            GroupService.EnsureCanManageGroupDefinition(actingUser.Current.Role, actingUser.Current.ClientId, scope);
        }
        catch (GroupAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        await keycloak.AssignClientRolesToGroupAsync(groupId, appClientId, request.Features, cancellationToken);
        await LogAsync("AssignFeatures", groupId, after: request, cancellationToken: cancellationToken);

        return NoContent();
    }

    [HttpGet("{groupId}/members")]
    public async Task<ActionResult<IReadOnlyList<GroupMemberResponse>>> ListMembers(
        string appClientId, string groupId, CancellationToken cancellationToken)
    {
        var members = await keycloak.GetGroupMembersAsync(groupId, cancellationToken);
        return Ok(members.Select(m => new GroupMemberResponse(m.UserId, m.Username)).ToList());
    }

    [HttpPost("{groupId}/members")]
    public async Task<ActionResult> AddMember(
        string groupId, [FromQuery] string path, [FromBody] AddMemberRequest request, CancellationToken cancellationToken)
    {
        var scope = GroupScope.FromPath(path);

        try
        {
            GroupService.EnsureCanManageMembership(actingUser.Current.Role, actingUser.Current.ClientId, scope, request.ClientId);
        }
        catch (GroupAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        await keycloak.AddUserToGroupAsync(request.UserId, groupId, cancellationToken);
        await LogAsync("AddMember", groupId, after: request, cancellationToken: cancellationToken);

        return NoContent();
    }

    [HttpDelete("{groupId}/members/{userId}")]
    public async Task<ActionResult> RemoveMember(
        string groupId, string userId, [FromQuery] string path, [FromQuery] string userClientId, CancellationToken cancellationToken)
    {
        var scope = GroupScope.FromPath(path);

        try
        {
            GroupService.EnsureCanManageMembership(actingUser.Current.Role, actingUser.Current.ClientId, scope, userClientId);
        }
        catch (GroupAccessDeniedException ex)
        {
            return Denied(ex.Message);
        }

        await keycloak.RemoveUserFromGroupAsync(userId, groupId, cancellationToken);
        await LogAsync("RemoveMember", groupId, before: new { userId, userClientId }, cancellationToken: cancellationToken);

        return NoContent();
    }

    [HttpPost("{groupId}/members:bulk")]
    public async Task<ActionResult> BulkAddMembers(
        string groupId, [FromQuery] string path, [FromBody] BulkAddMembersRequest request, CancellationToken cancellationToken)
    {
        var scope = GroupScope.FromPath(path);

        foreach (var member in request.Members)
        {
            try
            {
                GroupService.EnsureCanManageMembership(actingUser.Current.Role, actingUser.Current.ClientId, scope, member.ClientId);
            }
            catch (GroupAccessDeniedException ex)
            {
                return Denied(ex.Message);
            }
        }

        foreach (var member in request.Members)
        {
            await keycloak.AddUserToGroupAsync(member.UserId, groupId, cancellationToken);
        }

        await LogAsync("BulkAddMembers", groupId, after: request, cancellationToken: cancellationToken);

        return NoContent();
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
