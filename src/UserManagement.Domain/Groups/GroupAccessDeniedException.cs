namespace UserManagement.Domain.Groups;

/// <summary>Thrown when an acting user's base role/client scope doesn't permit a group action.</summary>
public sealed class GroupAccessDeniedException(string message) : Exception(message);
