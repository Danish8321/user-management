namespace UserManagement.Api.Dtos;

/// <summary>Request body for creating a group. <c>ClientId</c> is null for a Global-scoped group.</summary>
public sealed record CreateGroupRequest(string Name, string? ClientId);

public sealed record GroupResponse(string Id, string Name, string Path);

public sealed record GroupMemberResponse(string UserId, string Username);

/// <summary>Request body for replacing a group's feature (client-role) set for the calling app.</summary>
public sealed record AssignFeaturesRequest(IReadOnlyCollection<string> Features);

/// <summary>Request body for adding a single user to a group. <c>ClientId</c> is the target user's own client.</summary>
public sealed record AddMemberRequest(string UserId, string ClientId);

/// <summary>Request body for bulk-adding users to a group.</summary>
public sealed record BulkAddMembersRequest(IReadOnlyCollection<AddMemberRequest> Members);
