namespace UserManagement.Api.Auth;

/// <summary>Per-request mutable holder, written once by <see cref="ActingUserMiddleware"/>, read by controllers.</summary>
public sealed class ActingUserAccessor : IActingUserAccessor
{
    public ActingUser Current { get; set; } = null!;
}
