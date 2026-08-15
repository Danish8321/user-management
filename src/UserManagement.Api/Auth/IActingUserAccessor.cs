namespace UserManagement.Api.Auth;

/// <summary>Resolves the caller's identity for the current request. Populated by <see cref="ActingUserMiddleware"/>.</summary>
public interface IActingUserAccessor
{
    ActingUser Current { get; }
}
