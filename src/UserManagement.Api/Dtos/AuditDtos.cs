namespace UserManagement.Api.Dtos;

/// <summary>
/// Wire shape of one audit event. Deliberately not the <c>AuditEvent</c> entity: the entity is the
/// persistence row, and the API contract must not move every time that row does.
/// </summary>
public sealed record AuditEventResponse(
    Guid Id,
    string Actor,
    string Target,
    string Action,
    string? Before,
    string? After,
    DateTimeOffset Timestamp,
    string? ClientId);
