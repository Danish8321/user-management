using UserManagement.Domain.Groups;

namespace UserManagement.Api.Auth;

/// <summary>The caller's identity for this request: base role, and client-id if they're client-scoped.</summary>
public sealed record ActingUser(BaseRole Role, string? ClientId);
