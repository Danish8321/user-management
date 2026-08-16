using UserManagement.Domain.Groups;
using UserManagement.Domain.Roles;

namespace UserManagement.Api.Tests.Roles;

public class CustomRoleServiceTests
{
    // -- role definition (create/delete) --

    [Fact]
    public void OperationAdmin_can_create_an_org_wide_custom_role()
    {
        var exception = Record.Exception(() =>
            CustomRoleService.EnsureCanManageRoleDefinition(BaseRole.OperationAdmin, actingClientId: null, CustomRoleScope.Global()));

        Assert.Null(exception);
    }

    [Fact]
    public void ClientAdmin_cannot_create_an_org_wide_custom_role()
    {
        Assert.Throws<CustomRoleAccessDeniedException>(() =>
            CustomRoleService.EnsureCanManageRoleDefinition(BaseRole.ClientAdmin, actingClientId: "acme", CustomRoleScope.Global()));
    }

    [Fact]
    public void ClientAdmin_can_create_a_custom_role_scoped_to_their_own_client()
    {
        var exception = Record.Exception(() =>
            CustomRoleService.EnsureCanManageRoleDefinition(BaseRole.ClientAdmin, actingClientId: "acme", CustomRoleScope.ForClient("acme")));

        Assert.Null(exception);
    }

    [Fact]
    public void ClientAdmin_cannot_create_a_custom_role_scoped_to_another_client()
    {
        Assert.Throws<CustomRoleAccessDeniedException>(() =>
            CustomRoleService.EnsureCanManageRoleDefinition(BaseRole.ClientAdmin, actingClientId: "acme", CustomRoleScope.ForClient("other")));
    }

    [Fact]
    public void Client_role_can_never_manage_custom_role_definitions()
    {
        Assert.Throws<CustomRoleAccessDeniedException>(() =>
            CustomRoleService.EnsureCanManageRoleDefinition(BaseRole.Client, actingClientId: "acme", CustomRoleScope.ForClient("acme")));
    }

    // -- assignment (per-user, no Global-group carve-out: a custom role's scope IS the assignment scope) --

    [Fact]
    public void OperationAdmin_can_assign_any_custom_role_to_any_user()
    {
        var exception = Record.Exception(() =>
            CustomRoleService.EnsureCanAssignRole(
                BaseRole.OperationAdmin, actingClientId: null, CustomRoleScope.ForClient("acme"), targetUserClientId: "other"));

        Assert.Null(exception);
    }

    [Fact]
    public void ClientAdmin_can_assign_their_own_clients_custom_role_to_their_own_user()
    {
        var exception = Record.Exception(() =>
            CustomRoleService.EnsureCanAssignRole(
                BaseRole.ClientAdmin, actingClientId: "acme", CustomRoleScope.ForClient("acme"), targetUserClientId: "acme"));

        Assert.Null(exception);
    }

    [Fact]
    public void ClientAdmin_cannot_assign_a_custom_role_to_another_clients_user()
    {
        Assert.Throws<CustomRoleAccessDeniedException>(() =>
            CustomRoleService.EnsureCanAssignRole(
                BaseRole.ClientAdmin, actingClientId: "acme", CustomRoleScope.ForClient("acme"), targetUserClientId: "other"));
    }

    [Fact]
    public void ClientAdmin_cannot_assign_an_org_wide_custom_role()
    {
        Assert.Throws<CustomRoleAccessDeniedException>(() =>
            CustomRoleService.EnsureCanAssignRole(
                BaseRole.ClientAdmin, actingClientId: "acme", CustomRoleScope.Global(), targetUserClientId: "acme"));
    }

    // -- base-role escalation guard (admin-app permission client-roles only, not consuming-app features) --

    [Fact]
    public void Granted_permissions_within_the_assignees_role_ceiling_are_allowed()
    {
        var exception = Record.Exception(() =>
            CustomRoleService.EnsureNoBaseRoleEscalation(
                grantedAdminPermissions: ["manage-groups"], allowedForAssigneeBaseRole: ["manage-groups", "view-audit-log"]));

        Assert.Null(exception);
    }

    [Fact]
    public void Granted_permissions_are_allowed_when_no_permissions_are_requested()
    {
        var exception = Record.Exception(() =>
            CustomRoleService.EnsureNoBaseRoleEscalation(
                grantedAdminPermissions: [], allowedForAssigneeBaseRole: []));

        Assert.Null(exception);
    }

    [Fact]
    public void Granted_permissions_beyond_the_assignees_role_ceiling_are_rejected()
    {
        Assert.Throws<BaseRoleEscalationException>(() =>
            CustomRoleService.EnsureNoBaseRoleEscalation(
                grantedAdminPermissions: ["manage-groups", "operate-billing"], allowedForAssigneeBaseRole: ["manage-groups"]));
    }

    // -- scope attribute round-trip (Keycloak role attribute convention) --

    [Fact]
    public void Global_scope_round_trips_through_its_attribute_value()
    {
        var value = CustomRoleScope.Global().ToAttributeValue();
        Assert.Equal(CustomRoleScope.Global(), CustomRoleScope.FromAttributeValue(value));
    }

    [Fact]
    public void Client_scope_round_trips_through_its_attribute_value()
    {
        var value = CustomRoleScope.ForClient("acme").ToAttributeValue();
        Assert.Equal(CustomRoleScope.ForClient("acme"), CustomRoleScope.FromAttributeValue(value));
    }
}
