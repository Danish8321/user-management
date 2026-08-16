namespace UserManagement.Domain.Roles;

/// <summary>Thrown when a custom role would grant admin-app permissions beyond the assignee's base-role ceiling.</summary>
public sealed class BaseRoleEscalationException(string message) : Exception(message);
