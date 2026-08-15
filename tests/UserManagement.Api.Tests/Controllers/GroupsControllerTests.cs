using System.Net;
using System.Net.Http.Json;
using UserManagement.Api.Dtos;

namespace UserManagement.Api.Tests.Controllers;

public sealed class GroupsControllerTests : IClassFixture<GroupsApiFactory>
{
    private readonly GroupsApiFactory _factory;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public GroupsControllerTests(GroupsApiFactory factory) => _factory = factory;

    private HttpClient ClientAs(string role, string? clientId = null)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Role", role);
        if (clientId is not null)
        {
            client.DefaultRequestHeaders.Add("X-Client-Id", clientId);
        }

        return client;
    }

    [Fact]
    public async Task Any_authenticated_admin_can_list_groups_for_an_app()
    {
        _factory.Keycloak.Groups["clm-app"] = [new("group-1", "team-a", "/global/team-a")];
        var client = ClientAs("OperationAdmin");

        var response = await client.GetAsync("apps/clm-app/groups", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<List<GroupResponse>>(Ct);
        Assert.Equal("team-a", Assert.Single(body!).Name);
    }

    [Fact]
    public async Task Any_authenticated_admin_can_list_members_of_a_group()
    {
        _factory.Keycloak.Members["group-1"] = [new("user-1", "alice")];
        var client = ClientAs("OperationAdmin");

        var response = await client.GetAsync("apps/clm-app/groups/group-1/members", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<List<GroupMemberResponse>>(Ct);
        Assert.Equal("alice", Assert.Single(body!).Username);
    }

    [Fact]
    public async Task OperationAdmin_can_create_a_Global_group()
    {
        var client = ClientAs("OperationAdmin");

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups", new CreateGroupRequest("team-a", ClientId: null), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GroupResponse>(Ct);
        Assert.Equal("team-a", body!.Name);
        Assert.Equal("/global/team-a", body.Path);
    }

    [Fact]
    public async Task OperationAdmin_creating_a_group_appends_an_audit_event()
    {
        var client = ClientAs("OperationAdmin");

        await client.PostAsJsonAsync("apps/clm-app/groups", new CreateGroupRequest("audited-group", ClientId: null), Ct);

        var logged = Assert.Single(_factory.Audit.LoggedEvents, e => e.Action == "CreateGroup" && e.After != null && e.After.Contains("audited-group"));
        Assert.StartsWith("OperationAdmin", logged.Actor);
    }

    [Fact]
    public async Task ClientAdmin_cannot_create_a_Global_group()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups", new CreateGroupRequest("team-a", ClientId: null), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_can_create_a_group_scoped_to_their_own_client()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups", new CreateGroupRequest("team-a", ClientId: "acme"), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GroupResponse>(Ct);
        Assert.Equal("/clients/acme/team-a", body!.Path);
    }

    [Fact]
    public async Task ClientAdmin_cannot_create_a_group_scoped_to_another_client()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups", new CreateGroupRequest("team-a", ClientId: "other"), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task OperationAdmin_can_delete_a_group()
    {
        var client = ClientAs("OperationAdmin");

        var response = await client.DeleteAsync("apps/clm-app/groups/group-1?path=/global/team-a", Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_cannot_delete_another_clients_group()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.DeleteAsync("apps/clm-app/groups/group-1?path=/clients/other/team-a", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task OperationAdmin_can_assign_features_to_a_group()
    {
        var client = ClientAs("OperationAdmin");

        var response = await client.PutAsJsonAsync(
            "apps/clm-app/groups/group-1/features?path=/global/team-a",
            new AssignFeaturesRequest(["feature-a"]), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_cannot_assign_features_to_another_clients_group()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PutAsJsonAsync(
            "apps/clm-app/groups/group-1/features?path=/clients/other/team-a",
            new AssignFeaturesRequest(["feature-a"]), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_can_add_their_own_client_user_to_a_Global_group()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups/group-1/members?path=/global/team-a",
            new AddMemberRequest("user-1", "acme"), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_cannot_add_a_user_from_another_client()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups/group-1/members?path=/clients/acme/team-a",
            new AddMemberRequest("user-1", "other"), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_can_remove_their_own_client_user_from_a_group()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.DeleteAsync(
            "apps/clm-app/groups/group-1/members/user-1?path=/clients/acme/team-a&userClientId=acme", Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task OperationAdmin_can_bulk_add_members_from_any_client()
    {
        var client = ClientAs("OperationAdmin");

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups/group-1/members:bulk?path=/global/team-a",
            new BulkAddMembersRequest([new AddMemberRequest("user-1", "acme"), new AddMemberRequest("user-2", "other")]), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_bulk_add_rejects_if_any_user_belongs_to_another_client()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups/group-1/members:bulk?path=/clients/acme/team-a",
            new BulkAddMembersRequest([new AddMemberRequest("user-1", "acme"), new AddMemberRequest("user-2", "other")]), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Missing_X_Role_header_is_rejected()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "apps/clm-app/groups", new CreateGroupRequest("team-a", ClientId: null), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
