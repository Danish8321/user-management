using UserManagement.Domain.Groups;
using UserManagement.Domain.Roles;

namespace UserManagement.Api.Tests.Roles;

public sealed class AdminAppPermissionsTests
{
    [Fact]
    public void Operation_admin_may_hold_the_whole_catalog()
    {
        Assert.Equal(AdminAppPermissions.All.Order(), AdminAppPermissions.AllowedFor(BaseRole.OperationAdmin).Order());
    }

    [Fact]
    public void Client_admin_may_not_hold_the_org_wide_permissions()
    {
        var allowed = AdminAppPermissions.AllowedFor(BaseRole.ClientAdmin);

        Assert.Contains(AdminAppPermissions.ManageGroups, allowed);
        Assert.Contains(AdminAppPermissions.ManageCustomRoles, allowed);
        Assert.Contains(AdminAppPermissions.ViewAuditLog, allowed);
        Assert.DoesNotContain(AdminAppPermissions.ManageAllClients, allowed);
    }

    [Fact]
    public void Client_base_role_may_hold_no_admin_permission_at_all()
    {
        Assert.Empty(AdminAppPermissions.AllowedFor(BaseRole.Client));
    }

    [Fact]
    public void The_ceiling_never_exceeds_the_catalog()
    {
        foreach (var role in Enum.GetValues<BaseRole>())
        {
            Assert.Empty(AdminAppPermissions.AllowedFor(role).Except(AdminAppPermissions.All));
        }
    }

    [Fact]
    public void A_client_users_ceiling_rejects_a_role_carrying_an_admin_permission()
    {
        Assert.Throws<BaseRoleEscalationException>(() => CustomRoleService.EnsureNoBaseRoleEscalation(
            [AdminAppPermissions.ManageGroups], AdminAppPermissions.AllowedFor(BaseRole.Client)));
    }

    [Fact]
    public void A_client_admins_ceiling_accepts_manage_groups_but_not_manage_all_clients()
    {
        var ceiling = AdminAppPermissions.AllowedFor(BaseRole.ClientAdmin);

        CustomRoleService.EnsureNoBaseRoleEscalation([AdminAppPermissions.ManageGroups], ceiling);

        Assert.Throws<BaseRoleEscalationException>(
            () => CustomRoleService.EnsureNoBaseRoleEscalation([AdminAppPermissions.ManageAllClients], ceiling));
    }
}
