using System.Net;
using System.Net.Http.Json;
using UserManagement.Api.Dtos;

namespace UserManagement.Api.Tests.EndToEnd;

/// <summary>
/// Full-stack test against real Keycloak + Postgres (Testcontainers): union resolution and
/// cross-app isolation, exercised through the real HTTP pipeline rather than unit tests of
/// GroupService/EffectiveRolesController in isolation.
/// </summary>
public sealed class EffectiveAccessE2ETests : IClassFixture<EndToEndFixture>
{
    private readonly EndToEndFixture _fixture;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public EffectiveAccessE2ETests(EndToEndFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Effective_roles_union_across_two_groups_in_the_same_app_and_never_leak_another_apps_roles()
    {
        var admin = _fixture.ClientAs("OperationAdmin");
        var aliceId = await _fixture.GetUserIdAsync("alice", Ct);

        // Create two fresh clm-app groups (not the realm-fixture's team-a/team-b, whose paths
        // predate the /global/... convention the app's own CreateGroupAsync produces) and give
        // alice one role from each, to exercise the union.
        var groupOne = await CreateGroupAsync(admin, "clm-app", "e2e-group-one", global: true, Ct);
        await AssignFeaturesAsync(admin, "clm-app", groupOne, ["feature-a"], Ct);
        await AddMemberAsync(admin, "clm-app", groupOne, aliceId, "clm-app", Ct);

        var groupTwo = await CreateGroupAsync(admin, "clm-app", "e2e-group-two", global: true, Ct);
        await AssignFeaturesAsync(admin, "clm-app", groupTwo, ["feature-b"], Ct);
        await AddMemberAsync(admin, "clm-app", groupTwo, aliceId, "clm-app", Ct);

        // Create an other-app group, assign it other-feature, and add alice — must never surface
        // in clm-app's effective-roles for alice, and clm-app's roles must never surface for other-app.
        var otherGroup = await CreateGroupAsync(admin, "other-app", "team-x", global: true, Ct);
        await AssignFeaturesAsync(admin, "other-app", otherGroup, ["other-feature"], Ct);
        await AddMemberAsync(admin, "other-app", otherGroup, aliceId, "clm-app", Ct);

        var clmAppCaller = _fixture.ClientForApp("clm-app");
        var clmRoles = await clmAppCaller.GetFromJsonAsync<List<string>>(
            $"apps/clm-app/users/{aliceId}/effective-roles", Ct);
        Assert.Equal(["feature-a", "feature-b"], clmRoles!.OrderBy(r => r));

        var otherAppCaller = _fixture.ClientForApp("other-app");
        var otherRoles = await otherAppCaller.GetFromJsonAsync<List<string>>(
            $"apps/other-app/users/{aliceId}/effective-roles", Ct);
        Assert.Equal(["other-feature"], otherRoles);
    }

    [Fact]
    public async Task Effective_roles_endpoint_rejects_a_caller_asking_for_another_apps_roles()
    {
        var aliceId = await _fixture.GetUserIdAsync("alice", Ct);
        var clmAppCaller = _fixture.ClientForApp("clm-app");

        var response = await clmAppCaller.GetAsync($"apps/other-app/users/{aliceId}/effective-roles", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Client_admin_cannot_create_a_Global_group_via_the_real_api()
    {
        var clientAdmin = _fixture.ClientAs("ClientAdmin", "clm-app");

        var response = await clientAdmin.PostAsJsonAsync(
            "apps/clm-app/groups", new CreateGroupRequest("should-not-exist", ClientId: null), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Client_admin_cannot_touch_another_clients_group_via_the_real_api()
    {
        var admin = _fixture.ClientAs("OperationAdmin");
        var otherClientsGroup = await CreateGroupAsync(admin, "other-app", "acme-owned", global: false, Ct);

        var clientAdmin = _fixture.ClientAs("ClientAdmin", "clm-app");
        var response = await clientAdmin.DeleteAsync(
            $"apps/other-app/groups/{otherClientsGroup.Id}?path={Uri.EscapeDataString(otherClientsGroup.Path)}", Ct);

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

    private static async Task AssignFeaturesAsync(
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
}
