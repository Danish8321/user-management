using UserManagement.Domain.Groups;

namespace UserManagement.Api.Auth;

/// <summary>
/// Stub caller-identity resolution: reads trusted X-Role / X-Client-Id headers.
/// Not real authentication — a placeholder until Keycloak JWT bearer auth lands.
/// Missing/unknown X-Role yields 401.
/// </summary>
public sealed class ActingUserMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ActingUserAccessor accessor)
    {
        if (!context.Request.Headers.TryGetValue("X-Role", out var roleHeader)
            || !Enum.TryParse<BaseRole>(roleHeader, ignoreCase: true, out var role))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var clientId = context.Request.Headers.TryGetValue("X-Client-Id", out var clientIdHeader)
            ? clientIdHeader.ToString()
            : null;

        accessor.Current = new ActingUser(role, string.IsNullOrWhiteSpace(clientId) ? null : clientId);

        await next(context);
    }
}
