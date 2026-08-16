namespace UserManagement.Domain.Roles;

/// <summary>Thrown when an acting user's base role/client scope doesn't permit a custom-role action.</summary>
public sealed class CustomRoleAccessDeniedException(string message) : Exception(message);
