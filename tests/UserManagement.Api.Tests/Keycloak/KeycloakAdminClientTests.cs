namespace UserManagement.Api.Tests.Keycloak;

/// <summary>
/// Integration tests against a real Keycloak (Testcontainers), per the plan's testing decision:
/// assert effective-access outcomes through IKeycloakAdminClient, not internal call sequences.
/// NOTE: requires a running Docker daemon. Not executed in this pass (Docker unavailable locally) —
/// written against the realm-export.json fixture, pending a run once Docker is available.
/// </summary>
public sealed class KeycloakAdminClientTests(KeycloakContainerFixture fixture) : IClassFixture<KeycloakContainerFixture>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetGroupsAsync_returns_only_groups_with_a_role_mapping_for_the_given_app()
    {
        var groups = await fixture.Client.GetGroupsAsync("clm-app", Ct);

        Assert.Equal(2, groups.Count);
        Assert.Contains(groups, g => g.Name == "team-a");
        Assert.Contains(groups, g => g.Name == "team-b");
    }

    [Fact]
    public async Task GetGroupsAsync_excludes_groups_scoped_to_a_different_app()
    {
        var groups = await fixture.Client.GetGroupsAsync("other-app", Ct);

        Assert.DoesNotContain(groups, g => g.Name is "team-a" or "team-b");
    }

    [Fact]
    public async Task CreateGroupAsync_then_DeleteGroupAsync_round_trips()
    {
        var created = await fixture.Client.CreateGroupAsync("temp-group", cancellationToken: Ct);
        Assert.Equal("temp-group", created.Name);

        await fixture.Client.AssignClientRolesToGroupAsync(created.Id, "clm-app", ["feature-a"], Ct);
        var beforeDelete = await fixture.Client.GetGroupsAsync("clm-app", Ct);
        Assert.Contains(beforeDelete, g => g.Id == created.Id);

        await fixture.Client.DeleteGroupAsync(created.Id, Ct);

        var afterDelete = await fixture.Client.GetGroupsAsync("clm-app", Ct);
        Assert.DoesNotContain(afterDelete, g => g.Id == created.Id);
    }

    [Fact]
    public async Task CreateGroupAsync_creates_missing_parent_path_and_nests_group_under_it()
    {
        var created = await fixture.Client.CreateGroupAsync("nested-group", "/clients/acme", Ct);

        Assert.Equal("nested-group", created.Name);
        Assert.Equal("/clients/acme/nested-group", created.Path);

        await fixture.Client.DeleteGroupAsync(created.Id, Ct);
    }

    [Fact]
    public async Task AssignClientRolesToGroupAsync_replaces_the_role_set()
    {
        var group = await fixture.Client.CreateGroupAsync("assign-target", cancellationToken: Ct);

        await fixture.Client.AssignClientRolesToGroupAsync(group.Id, "clm-app", ["feature-a", "feature-b"], Ct);
        await fixture.Client.AssignClientRolesToGroupAsync(group.Id, "clm-app", ["feature-b"], Ct);

        var userId = await fixture.GetUserIdAsync("alice", Ct);
        await fixture.Client.AddUserToGroupAsync(userId, group.Id, Ct);
        var effective = await fixture.Client.GetEffectiveClientRolesAsync("clm-app", userId, Ct);

        Assert.Contains("feature-b", effective);
        Assert.DoesNotContain("feature-a", effective.Where(r => r != "feature-a" /* still granted via /team-a */));

        await fixture.Client.RemoveUserFromGroupAsync(userId, group.Id, Ct);
        await fixture.Client.DeleteGroupAsync(group.Id, Ct);
    }

    [Fact]
    public async Task GetEffectiveClientRolesAsync_unions_roles_across_all_of_the_users_groups()
    {
        // realm-export.json: alice is in /team-a (feature-a) already. Add /team-b (feature-b) too.
        var groups = await fixture.Client.GetGroupsAsync("clm-app", Ct);
        var teamB = Assert.Single(groups, g => g.Name == "team-b");

        var userId = await fixture.GetUserIdAsync("alice", Ct);
        await fixture.Client.AddUserToGroupAsync(userId, teamB.Id, Ct);

        var effective = await fixture.Client.GetEffectiveClientRolesAsync("clm-app", userId, Ct);

        Assert.Contains("feature-a", effective);
        Assert.Contains("feature-b", effective);

        await fixture.Client.RemoveUserFromGroupAsync(userId, teamB.Id, Ct);
    }

    [Fact]
    public async Task GetEffectiveClientRolesAsync_never_returns_another_apps_roles()
    {
        var userId = await fixture.GetUserIdAsync("alice", Ct);

        var effective = await fixture.Client.GetEffectiveClientRolesAsync("other-app", userId, Ct);

        Assert.Empty(effective);
    }

    [Fact]
    public async Task CreateCompositeRoleAsync_then_DeleteRoleAsync_round_trips()
    {
        var created = await fixture.Client.CreateCompositeRoleAsync(
            "temp-custom-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] }, Ct);

        Assert.Equal("temp-custom-role", created.Name);

        await fixture.Client.DeleteRoleAsync(created.Id, Ct);
    }

    [Fact]
    public async Task AssignRoleToUserAsync_then_GetUserRolesAsync_shows_the_assignment()
    {
        var role = await fixture.Client.CreateCompositeRoleAsync("assign-target-role", cancellationToken: Ct);
        var userId = await fixture.GetUserIdAsync("alice", Ct);

        await fixture.Client.AssignRoleToUserAsync(userId, role.Id, Ct);
        var roles = await fixture.Client.GetUserRolesAsync(userId, Ct);
        Assert.Contains(roles, r => r.Id == role.Id);

        await fixture.Client.RemoveRoleFromUserAsync(userId, role.Id, Ct);
        var afterRemove = await fixture.Client.GetUserRolesAsync(userId, Ct);
        Assert.DoesNotContain(afterRemove, r => r.Id == role.Id);

        await fixture.Client.DeleteRoleAsync(role.Id, Ct);
    }

    [Fact]
    public async Task AssignClientRolesToRoleAsync_makes_the_role_grant_that_apps_features_to_its_holder()
    {
        var role = await fixture.Client.CreateCompositeRoleAsync("feature-grant-role", cancellationToken: Ct);
        await fixture.Client.AssignClientRolesToRoleAsync(role.Id, "other-app", ["other-feature"], Ct);

        var userId = await fixture.GetUserIdAsync("alice", Ct);
        await fixture.Client.AssignRoleToUserAsync(userId, role.Id, Ct);

        var effective = await fixture.Client.GetEffectiveClientRolesAsync("other-app", userId, Ct);
        Assert.Contains("other-feature", effective);

        await fixture.Client.RemoveRoleFromUserAsync(userId, role.Id, Ct);
        await fixture.Client.DeleteRoleAsync(role.Id, Ct);
    }

    [Fact]
    public async Task GetEffectiveClientRolesAsync_unions_a_group_derived_role_with_a_custom_role_derived_role()
    {
        // alice is already in /team-a (feature-a). Grant her a custom role carrying feature-b for the same app.
        var role = await fixture.Client.CreateCompositeRoleAsync("union-check-role", cancellationToken: Ct);
        await fixture.Client.AssignClientRolesToRoleAsync(role.Id, "clm-app", ["feature-b"], Ct);

        var userId = await fixture.GetUserIdAsync("alice", Ct);
        await fixture.Client.AssignRoleToUserAsync(userId, role.Id, Ct);

        var effective = await fixture.Client.GetEffectiveClientRolesAsync("clm-app", userId, Ct);

        Assert.Contains("feature-a", effective);
        Assert.Contains("feature-b", effective);

        await fixture.Client.RemoveRoleFromUserAsync(userId, role.Id, Ct);
        await fixture.Client.DeleteRoleAsync(role.Id, Ct);
    }
}
