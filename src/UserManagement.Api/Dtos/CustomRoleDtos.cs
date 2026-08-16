namespace UserManagement.Api.Dtos;

/// <summary>Request body for creating a custom role. <c>ClientId</c> is null for an org-wide role.</summary>
public sealed record CreateCustomRoleRequest(string Name, string? ClientId);

public sealed record CustomRoleResponse(string Id, string Name, string? ClientId);

/// <summary>Request body for replacing a custom role's client-role composites for the target app.</summary>
public sealed record AssignRoleFeaturesRequest(IReadOnlyCollection<string> Features);

/// <summary>Request body for assigning a custom role to a user. <c>ClientId</c> is the target user's own client.</summary>
public sealed record AssignRoleToUserRequest(string UserId, string ClientId);
