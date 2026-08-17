using System.Net;
using System.Net.Http.Json;
using UserManagement.Api.Dtos;

namespace UserManagement.Api.Tests.EndToEnd;

/// <summary>
/// Full-stack audit trail against real Keycloak + Postgres (Testcontainers): real mutations through
/// the HTTP pipeline, then read back through <c>GET /audit</c>. Nothing here writes audit rows
/// directly — if a controller stops logging, these tests fail, which is the point.
/// </summary>
public sealed class AuditTrailE2ETests(EndToEndFixture fixture) : IClassFixture<EndToEndFixture>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Real_mutations_appear_in_the_trail_with_their_actor_target_and_action()
    {
        var admin = fixture.ClientAs("OperationAdmin");
        var aliceId = await fixture.GetUserIdAsync("alice", Ct);

        var group = await CreateGroupAsync(admin, "clm-app", "e2e-audit-group", Ct);
        await AddMemberAsync(admin, "clm-app", group, aliceId, Ct);
        var role = await CreateCustomRoleAsync(admin, "e2e-audit-role", clientId: null, Ct);

        var groupEvents = await ReadAsync(admin, $"audit?target={group.Id}", Ct);
        Assert.Contains(groupEvents, e => e.Action == "CreateGroup");
        Assert.Contains(groupEvents, e => e.Action == "AddMember");
        Assert.All(groupEvents, e => Assert.Equal("OperationAdmin:-", e.Actor));

        var roleEvents = await ReadAsync(admin, $"audit?target={role.Id}", Ct);
        var created = Assert.Single(roleEvents, e => e.Action == "CreateCustomRole");
        Assert.Contains("e2e-audit-role", created.After);
    }

    [Fact]
    public async Task The_trail_is_newest_first()
    {
        var admin = fixture.ClientAs("OperationAdmin");

        await CreateCustomRoleAsync(admin, "e2e-audit-order-one", clientId: null, Ct);
        await CreateCustomRoleAsync(admin, "e2e-audit-order-two", clientId: null, Ct);

        var events = await ReadAsync(admin, "audit", Ct);

        Assert.Equal(events.OrderByDescending(e => e.Timestamp), events);
    }

    [Fact]
    public async Task Client_admins_read_is_narrowed_to_their_own_clients_events()
    {
        var admin = fixture.ClientAs("OperationAdmin");
        var clientAdmin = fixture.ClientAs("ClientAdmin", "clm-app");

        // One event with no client (Operation Admin) and one owned by clm-app, so a leak is visible.
        await CreateCustomRoleAsync(admin, "e2e-audit-scope-global", clientId: null, Ct);
        await CreateCustomRoleAsync(clientAdmin, "e2e-audit-scope-client", clientId: "clm-app", Ct);

        var events = await ReadAsync(clientAdmin, "audit?take=200", Ct);

        Assert.NotEmpty(events);
        Assert.All(events, e => Assert.Equal("clm-app", e.ClientId));
    }

    [Fact]
    public async Task Client_admin_asking_for_another_clients_events_gets_their_own_not_a_rejection()
    {
        var clientAdmin = fixture.ClientAs("ClientAdmin", "clm-app");
        await CreateCustomRoleAsync(clientAdmin, "e2e-audit-cross-read", clientId: "clm-app", Ct);

        var response = await clientAdmin.GetAsync("audit?clientId=other-app&take=200", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var events = (await response.Content.ReadFromJsonAsync<List<AuditEventResponse>>(Ct))!;
        Assert.NotEmpty(events);
        Assert.All(events, e => Assert.Equal("clm-app", e.ClientId));
    }

    [Fact]
    public async Task A_consuming_app_user_may_not_read_the_trail_at_all()
    {
        var response = await fixture.ClientAs("Client", "clm-app").GetAsync("audit", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<List<AuditEventResponse>> ReadAsync(HttpClient client, string url, CancellationToken ct)
    {
        var response = await client.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<AuditEventResponse>>(ct))!;
    }

    private static async Task<GroupResponse> CreateGroupAsync(
        HttpClient admin, string appClientId, string name, CancellationToken ct)
    {
        var response = await admin.PostAsJsonAsync(
            $"apps/{appClientId}/groups", new CreateGroupRequest(name, ClientId: null), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GroupResponse>(ct))!;
    }

    private static async Task AddMemberAsync(
        HttpClient admin, string appClientId, GroupResponse group, string userId, CancellationToken ct)
    {
        var response = await admin.PostAsJsonAsync(
            $"apps/{appClientId}/groups/{group.Id}/members?path={Uri.EscapeDataString(group.Path)}",
            new AddMemberRequest(userId, appClientId), ct);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<CustomRoleResponse> CreateCustomRoleAsync(
        HttpClient admin, string name, string? clientId, CancellationToken ct)
    {
        var response = await admin.PostAsJsonAsync("custom-roles", new CreateCustomRoleRequest(name, clientId), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CustomRoleResponse>(ct))!;
    }
}
