using UserManagement.Domain.Groups;

namespace UserManagement.Api.Auth;

/// <summary>
/// Stub caller-identity resolution: reads trusted X-Role / X-Client-Id headers.
/// Not real authentication — a placeholder until Keycloak JWT bearer auth lands.
/// Admin routes (group management) need X-Role and 401 without it. Service-to-service routes
/// (effective-roles, called by another app's backend with its own client credentials, not an
/// acting admin) only need X-Client-Id — no X-Role is sent for those.
/// </summary>
public sealed class ActingUserMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ActingUserAccessor accessor)
    {
        // Dev-only OpenAPI document: no caller identity to check, and it's how the client's
        // type generator (openapi-typescript) reads the contract - never gate it.
        if (context.Request.Path.StartsWithSegments("/openapi"))
        {
            await next(context);
            return;
        }

        var clientId = context.Request.Headers.TryGetValue("X-Client-Id", out var clientIdHeader)
            ? clientIdHeader.ToString()
            : null;
        clientId = string.IsNullOrWhiteSpace(clientId) ? null : clientId;

        var isServiceRoute = context.Request.Path.Value?.Contains("/effective-roles", StringComparison.OrdinalIgnoreCase) == true;

        if (!context.Request.Headers.TryGetValue("X-Role", out var roleHeader)
            || !Enum.TryParse<BaseRole>(roleHeader, ignoreCase: true, out var role))
        {
            if (!isServiceRoute)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            accessor.Current = new ActingUser(default, clientId);
            await next(context);
            return;
        }

        accessor.Current = new ActingUser(role, clientId);

        await next(context);
    }
}
