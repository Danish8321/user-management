namespace UserManagement.Domain.Audit;

public sealed class AuditAccessDeniedException(string message) : Exception(message);
