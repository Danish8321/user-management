using Microsoft.AspNetCore.Mvc;
using UserManagement.Api.Auth;
using UserManagement.Api.Dtos;
using UserManagement.Domain.Audit;

namespace UserManagement.Api.Controllers;

/// <summary>
/// Read-only view of the audit trail (issue 001 stories 18, 19). The caller's requested query goes
/// through <see cref="AuditReadService.ScopeToActor"/> before it ever reaches the reader, so a
/// Client Admin's over-broad filter comes back narrowed rather than refused.
/// </summary>
[ApiController]
[Route("audit")]
public sealed class AuditController(IActingUserAccessor actingUser, IAuditReader reader) : ControllerBase
{
    /// <summary>Upper bound on one page, so no caller can drain the whole trail in a single request.</summary>
    private const int MaxTake = 200;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AuditEventResponse>>> List(
        [FromQuery] string? clientId,
        [FromQuery] string? action,
        [FromQuery] string? target,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        var requested = new AuditQuery(clientId, action, target, Math.Max(0, skip), Math.Clamp(take, 1, MaxTake));

        AuditQuery scoped;
        try
        {
            scoped = AuditReadService.ScopeToActor(actingUser.Current.Role, actingUser.Current.ClientId, requested);
        }
        catch (AuditAccessDeniedException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { reason = ex.Message });
        }

        var events = await reader.QueryAsync(scoped, cancellationToken);

        return Ok(events.Select(e => new AuditEventResponse(
            e.Id, e.Actor, e.Target, e.Action, e.Before, e.After, e.Timestamp, e.ClientId)).ToList());
    }
}
