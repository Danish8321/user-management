namespace UserManagement.Domain.Groups;

/// <summary>
/// Thrown when a feature (client-role) assignment would make a group span more than one
/// consuming app — a hard isolation boundary (issue 001), never allowed regardless of role.
/// </summary>
public sealed class CrossAppGroupAssignmentException(string message) : Exception(message);
