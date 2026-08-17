using System.Net;
using System.Net.Http.Json;
using UserManagement.Api.Dtos;
using UserManagement.Domain.Roles;

namespace UserManagement.Api.Tests.EndToEnd;

/// <summary>
/// Full-stack test against real Keycloak + Postgres (Testcontainers): custom-role union with
/// group-derived roles, Client Admin scoping/isolation, and the base-role-escalation guard
/// (<c>CustomRoleService.EnsureNoBaseRoleEscalation</c>), exercised through the real HTTP
/// pipeline. Closes ticket 005 — the admin app's own permission client-roles now have an HTTP
/// path (plan-008), so the guard is reachable here instead of unit-level only.
/// </summary>
public sealed class CustomRoleAccessE2ETests : IClassFixture<EndToEndFixture>
{
    private readonly EndToEndFixture _fixture;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public CustomRoleAccessE2ETests(EndToEndFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Effective_roles_union_a_group_derived_role_with_a_custom_role_derived_role_for_the_same_app()
    {
        var admin = _fixture.ClientAs("OperationAdmin");
        var aliceId = await _fixture.GetUserIdAsync("alice", Ct);

        var group = await CreateGroupAsync(admin, "clm-app", "e2e-role-union-group", global: true, Ct);
        await AssignGroupFeaturesAsync(admin, "clm-app", group, ["feature-a"], Ct);
        await AddMemberAsync(admin, "clm-app", group, aliceId, "clm-app", Ct);

        var role = await CreateCustomRoleAsync(admin, "e2e-role-union-role", clientId: null, Ct);
        await AssignRoleFeaturesAsync(admin, role.Id, "clm-app", ["feature-b"], Ct);
        await AssignRoleToUserAsync(admin, role.Id, aliceId, "clm-app", Ct);

        var clmAppCaller = _fixture.ClientForApp("clm-app");
        var effective = await clmAppCaller.GetFromJsonAsync<List<string>>(
            $"apps/clm-app/users/{aliceId}/effective-roles", Ct);

        Assert.Equal(["feature-a", "feature-b"], effective!.OrderBy(r => r));

        var access = await admin.GetFromJsonAsync<UserAccessResponse>(
            $"apps/clm-app/users/{aliceId}/access", Ct);
        Assert.Contains(access!.Groups, g => g.Id == group.Id);
        Assert.Contains(access.CustomRoles, r => r.Id == role.Id);
        Assert.Equal(["feature-a", "feature-b"], access.EffectiveRoles.OrderBy(r => r));
    }

    [Fact]
    public async Task Client_admin_cannot_create_an_org_wide_custom_role_via_the_real_api()
    {
        var clientAdmin = _fixture.ClientAs("ClientAdmin", "clm-app");

        var response = await clientAdmin.PostAsJsonAsync(
            "custom-roles", new CreateCustomRoleRequest("should-not-exist", ClientId: null), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Client_admin_cannot_assign_a_custom_role_to_another_clients_user_via_the_real_api()
    {
        var admin = _fixture.ClientAs("OperationAdmin");
        var role = await CreateCustomRoleAsync(admin, "e2e-cross-client-role", clientId: "clm-app", Ct);
        var aliceId = await _fixture.GetUserIdAsync("alice", Ct);

        var clientAdmin = _fixture.ClientAs("ClientAdmin", "clm-app");
        var response = await clientAdmin.PostAsJsonAsync(
            $"custom-roles/{role.Id}/assignments", new AssignRoleToUserRequest(aliceId, "other-app"), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Custom_role_derived_access_never_leaks_into_another_apps_effective_roles()
    {
        var admin = _fixture.ClientAs("OperationAdmin");
        var aliceId = await _fixture.GetUserIdAsync("alice", Ct);

        var role = await CreateCustomRoleAsync(admin, "e2e-isolation-role", clientId: null, Ct);
        await AssignRoleFeaturesAsync(admin, role.Id, "clm-app", ["feature-a"], Ct);
        await AssignRoleToUserAsync(admin, role.Id, aliceId, "clm-app", Ct);

        var otherAppCaller = _fixture.ClientForApp("other-app");
        var otherRoles = await otherAppCaller.GetFromJsonAsync<List<string>>(
            $"apps/other-app/users/{aliceId}/effective-roles", Ct);

        Assert.DoesNotContain("feature-a", otherRoles!);
    }

    [Fact]
    public async Task A_role_carrying_admin_app_permissions_cannot_be_assigned_to_a_Client_base_role_user()
    {
        var admin = _fixture.ClientAs("OperationAdmin");
        var role = await CreateCustomRoleAsync(admin, "e2e-powerful-role", clientId: null, Ct);
        await AssignRoleFeaturesAsync(admin, role.Id, "user-management-app", [AdminAppPermissions.ManageGroups], Ct);
        var carolId = await _fixture.GetUserIdAsync("carol", Ct);

        var response = await admin.PostAsJsonAsync(
            $"custom-roles/{role.Id}/assignments", new AssignRoleToUserRequest(carolId, "clm-app"), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_role_carrying_admin_app_permissions_can_be_assigned_to_a_ClientAdmin_base_role_user()
    {
        var admin = _fixture.ClientAs("OperationAdmin");
        var role = await CreateCustomRoleAsync(admin, "e2e-powerful-role-ok", clientId: null, Ct);
        await AssignRoleFeaturesAsync(admin, role.Id, "user-management-app", [AdminAppPermissions.ManageGroups], Ct);
        var bobId = await _fixture.GetUserIdAsync("bob", Ct);

        var response = await admin.PostAsJsonAsync(
            $"custom-roles/{role.Id}/assignments", new AssignRoleToUserRequest(bobId, "clm-app"), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Widening_a_role_already_held_by_a_Client_base_role_user_is_rejected()
    {
        var admin = _fixture.ClientAs("OperationAdmin");
        var role = await CreateCustomRoleAsync(admin, "e2e-widen-role", clientId: null, Ct);
        var carolId = await _fixture.GetUserIdAsync("carol", Ct);
        await AssignRoleToUserAsync(admin, role.Id, carolId, "clm-app", Ct);

        var response = await admin.PutAsJsonAsync(
            $"custom-roles/{role.Id}/apps/user-management-app/features",
            new AssignRoleFeaturesRequest([AdminAppPermissions.ManageGroups]), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<GroupResponse> CreateGroupAsync(
        HttpClient admin, string appClientId, string name, bool global, CancellationToken ct)
    {
        var response = await admin.PostAsJsonAsync(
            $"apps/{appClientId}/groups", new CreateGroupRequest(name, ClientId: global ? null : appClientId), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GroupResponse>(ct))!;
    }

    private static async Task AssignGroupFeaturesAsync(
        HttpClient admin, string appClientId, GroupResponse group, IReadOnlyCollection<string> features, CancellationToken ct)
    {
        var response = await admin.PutAsJsonAsync(
            $"apps/{appClientId}/groups/{group.Id}/features?path={Uri.EscapeDataString(group.Path)}",
            new AssignFeaturesRequest(features), ct);
        response.EnsureSuccessStatusCode();
    }

    private static async Task AddMemberAsync(
        HttpClient admin, string appClientId, GroupResponse group, string userId, string userClientId, CancellationToken ct)
    {
        var response = await admin.PostAsJsonAsync(
            $"apps/{appClientId}/groups/{group.Id}/members?path={Uri.EscapeDataString(group.Path)}",
            new AddMemberRequest(userId, userClientId), ct);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<CustomRoleResponse> CreateCustomRoleAsync(
        HttpClient admin, string name, string? clientId, CancellationToken ct)
    {
        var response = await admin.PostAsJsonAsync("custom-roles", new CreateCustomRoleRequest(name, clientId), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CustomRoleResponse>(ct))!;
    }

    private static async Task AssignRoleFeaturesAsync(
        HttpClient admin, string roleId, string appClientId, IReadOnlyCollection<string> features, CancellationToken ct)
    {
        var response = await admin.PutAsJsonAsync(
            $"custom-roles/{roleId}/apps/{appClientId}/features", new AssignRoleFeaturesRequest(features), ct);
        response.EnsureSuccessStatusCode();
    }

    private static async Task AssignRoleToUserAsync(
        HttpClient admin, string roleId, string userId, string userClientId, CancellationToken ct)
    {
        var response = await admin.PostAsJsonAsync(
            $"custom-roles/{roleId}/assignments", new AssignRoleToUserRequest(userId, userClientId), ct);
        response.EnsureSuccessStatusCode();
    }
}
