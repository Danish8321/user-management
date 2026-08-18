namespace UserManagement.Domain.Groups;

/// <summary>
/// The 3 fixed outer-boundary roles every user has exactly one of (see issue 001).
/// Custom roles (out of scope for the groups slice) are additive sub-roles beneath these.
/// </summary>
public enum BaseRole
{
    OperationAdmin,
    ClientAdmin,
    Client,
}
