using UserManagement.Domain.Groups;

namespace UserManagement.Api.Tests.Groups;

public class GroupServiceTests
{
    // -- group definition (create/delete/assign features) --

    [Fact]
    public void OperationAdmin_can_create_a_Global_group()
    {
        var exception = Record.Exception(() =>
            GroupService.EnsureCanManageGroupDefinition(BaseRole.OperationAdmin, actingClientId: null, GroupScope.Global()));

        Assert.Null(exception);
    }

    [Fact]
    public void ClientAdmin_cannot_create_a_Global_group()
    {
        Assert.Throws<GroupAccessDeniedException>(() =>
            GroupService.EnsureCanManageGroupDefinition(BaseRole.ClientAdmin, actingClientId: "acme", GroupScope.Global()));
    }

    [Fact]
    public void ClientAdmin_can_create_a_group_scoped_to_their_own_client()
    {
        var exception = Record.Exception(() =>
            GroupService.EnsureCanManageGroupDefinition(BaseRole.ClientAdmin, actingClientId: "acme", GroupScope.ForClient("acme")));

        Assert.Null(exception);
    }

    [Fact]
    public void ClientAdmin_cannot_create_a_group_scoped_to_another_client()
    {
        Assert.Throws<GroupAccessDeniedException>(() =>
            GroupService.EnsureCanManageGroupDefinition(BaseRole.ClientAdmin, actingClientId: "acme", GroupScope.ForClient("other")));
    }

    [Fact]
    public void Client_role_can_never_manage_group_definitions()
    {
        Assert.Throws<GroupAccessDeniedException>(() =>
            GroupService.EnsureCanManageGroupDefinition(BaseRole.Client, actingClientId: "acme", GroupScope.ForClient("acme")));
    }

    // -- group membership (broader than definition: Client Admin may also touch Global groups) --

    [Fact]
    public void ClientAdmin_can_manage_membership_of_a_Global_group_for_their_own_users()
    {
        var exception = Record.Exception(() =>
            GroupService.EnsureCanManageMembership(
                BaseRole.ClientAdmin, actingClientId: "acme", GroupScope.Global(), targetUserClientId: "acme"));

        Assert.Null(exception);
    }

    [Fact]
    public void ClientAdmin_cannot_manage_membership_of_another_clients_group()
    {
        Assert.Throws<GroupAccessDeniedException>(() =>
            GroupService.EnsureCanManageMembership(
                BaseRole.ClientAdmin, actingClientId: "acme", GroupScope.ForClient("other"), targetUserClientId: "acme"));
    }

    [Fact]
    public void ClientAdmin_cannot_add_a_user_from_another_client_even_to_their_own_group()
    {
        Assert.Throws<GroupAccessDeniedException>(() =>
            GroupService.EnsureCanManageMembership(
                BaseRole.ClientAdmin, actingClientId: "acme", GroupScope.ForClient("acme"), targetUserClientId: "other"));
    }

    [Fact]
    public void OperationAdmin_can_manage_membership_of_any_group_for_any_user()
    {
        var exception = Record.Exception(() =>
            GroupService.EnsureCanManageMembership(
                BaseRole.OperationAdmin, actingClientId: null, GroupScope.ForClient("acme"), targetUserClientId: "other"));

        Assert.Null(exception);
    }

    // -- single-app isolation --

    [Fact]
    public void First_feature_assignment_to_a_group_is_always_allowed()
    {
        var exception = Record.Exception(() =>
            GroupService.EnsureSingleAppScope(groupAppClientId: null, targetAppClientId: "clm-app"));

        Assert.Null(exception);
    }

    [Fact]
    public void Reassigning_the_same_app_is_allowed()
    {
        var exception = Record.Exception(() =>
            GroupService.EnsureSingleAppScope(groupAppClientId: "clm-app", targetAppClientId: "clm-app"));

        Assert.Null(exception);
    }

    [Fact]
    public void Assigning_a_second_apps_roles_to_the_same_group_is_rejected()
    {
        Assert.Throws<CrossAppGroupAssignmentException>(() =>
            GroupService.EnsureSingleAppScope(groupAppClientId: "clm-app", targetAppClientId: "other-app"));
    }

    // -- scope round-trip (path convention) --

    [Theory]
    [InlineData("/global/team-a")]
    [InlineData("/clients/acme/team-a")]
    public void GroupScope_path_round_trips(string path)
    {
        var scope = GroupScope.FromPath(path);
        Assert.Equal(path, scope.ToPath("team-a"));
    }
}
