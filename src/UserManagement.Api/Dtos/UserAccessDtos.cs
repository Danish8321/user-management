namespace UserManagement.Api.Dtos;

public sealed record UserAccessGroupSummary(string Id, string Name, string Path);

public sealed record UserAccessCustomRoleSummary(string Id, string Name);

public sealed record UserAccessResponse(
    IReadOnlyList<UserAccessGroupSummary> Groups,
    IReadOnlyList<UserAccessCustomRoleSummary> CustomRoles,
    IReadOnlyList<string> EffectiveRoles);
