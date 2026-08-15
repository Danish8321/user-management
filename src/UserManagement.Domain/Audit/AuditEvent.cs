namespace UserManagement.Domain.Audit;

/// <summary>
/// One append-only record of a mutating group action. <c>Before</c>/<c>After</c> are opaque
/// diff payloads (JSON) — the domain doesn't interpret them, just carries them to storage.
/// </summary>
public sealed class AuditEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Actor { get; init; }
    public required string Target { get; init; }
    public required string Action { get; init; }
    public string? Before { get; init; }
    public string? After { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public string? ClientId { get; init; }
}
