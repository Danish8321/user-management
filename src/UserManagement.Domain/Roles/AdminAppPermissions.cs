using UserManagement.Domain.Groups;

namespace UserManagement.Domain.Roles;

/// <summary>
/// This admin app's own permission catalog (issue 001 story 21: a custom role may carry this app's
/// permissions as well as one consuming app's features) and the ceiling each base role may hold.
///
/// These names are client-roles on this app's own Keycloak client (<c>KeycloakOptions.AdminAppClientId</c>).
/// The catalog lives here rather than being read from Keycloak because it is a domain rule, not
/// configuration: the ceiling per base role is meaningless without knowing what each permission
/// means. Adding a permission is a code change in both places, deliberately.
/// </summary>
public static class AdminAppPermissions
{
    public const string ManageGroups = "manage-groups";
    public const string ManageCustomRoles = "manage-custom-roles";
    public const string ViewAuditLog = "view-audit-log";

    /// <summary>Org-wide administration — crosses client boundaries, so no Client Admin may hold it.</summary>
    public const string ManageAllClients = "manage-all-clients";

    public static IReadOnlyList<string> All { get; } =
        [ManageGroups, ManageCustomRoles, ViewAuditLog, ManageAllClients];

    private static readonly IReadOnlyList<string> ClientAdminCeiling =
        [ManageGroups, ManageCustomRoles, ViewAuditLog];

    /// <summary>
    /// The most a custom role may grant a user with this base role. A <see cref="BaseRole.Client"/>
    /// user may hold none: custom roles grant them consuming-app features only.
    /// </summary>
    public static IReadOnlyList<string> AllowedFor(BaseRole baseRole)
        => baseRole switch
        {
            BaseRole.OperationAdmin => All,
            BaseRole.ClientAdmin => ClientAdminCeiling,
            _ => [],
        };
}
