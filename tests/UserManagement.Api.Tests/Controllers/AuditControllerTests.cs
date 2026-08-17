using System.Net;
using System.Net.Http.Json;
using UserManagement.Api.Dtos;
using UserManagement.Domain.Audit;

namespace UserManagement.Api.Tests.Controllers;

/// <summary>Reuses GroupsApiFactory — same DI swaps, plus the fake IAuditReader.</summary>
public sealed class AuditControllerTests(GroupsApiFactory factory) : IClassFixture<GroupsApiFactory>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient ClientAs(string role, string? clientId = null)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Role", role);
        if (clientId is not null)
        {
            client.DefaultRequestHeaders.Add("X-Client-Id", clientId);
        }

        return client;
    }

    [Fact]
    public async Task OperationAdmin_reads_the_whole_trail_unfiltered()
    {
        factory.AuditReader.Events.Clear();
        factory.AuditReader.Events.Add(new AuditEvent
        {
            Actor = "OperationAdmin:-",
            Target = "group-1",
            Action = "CreateGroup",
            After = """{"name":"team-a"}""",
            Timestamp = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            ClientId = "acme",
        });

        var response = await ClientAs("OperationAdmin").GetAsync("audit", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(factory.AuditReader.LastQuery!.ClientId);

        var body = await response.Content.ReadFromJsonAsync<IReadOnlyList<AuditEventResponse>>(Ct);
        var single = Assert.Single(body!);
        Assert.Equal("CreateGroup", single.Action);
        Assert.Equal("group-1", single.Target);
        Assert.Equal("OperationAdmin:-", single.Actor);
        Assert.Equal("acme", single.ClientId);
    }

    [Fact]
    public async Task OperationAdmin_may_filter_by_any_client()
    {
        var response = await ClientAs("OperationAdmin").GetAsync("audit?clientId=other", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("other", factory.AuditReader.LastQuery!.ClientId);
    }

    [Fact]
    public async Task ClientAdmin_asking_for_another_clients_events_is_narrowed_not_rejected()
    {
        var response = await ClientAs("ClientAdmin", "acme").GetAsync("audit?clientId=other", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("acme", factory.AuditReader.LastQuery!.ClientId);
    }

    [Fact]
    public async Task ClientAdmin_asking_for_everything_is_narrowed_to_their_own_client()
    {
        var response = await ClientAs("ClientAdmin", "acme").GetAsync("audit", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("acme", factory.AuditReader.LastQuery!.ClientId);
    }

    [Fact]
    public async Task Action_target_and_paging_filters_reach_the_reader()
    {
        var response = await ClientAs("OperationAdmin").GetAsync("audit?action=DeleteGroup&target=g1&skip=10&take=25", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new AuditQuery(null, "DeleteGroup", "g1", 10, 25), factory.AuditReader.LastQuery);
    }

    [Fact]
    public async Task Take_is_capped_so_a_caller_cannot_pull_the_whole_trail_in_one_request()
    {
        var response = await ClientAs("OperationAdmin").GetAsync("audit?take=100000", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(200, factory.AuditReader.LastQuery!.Take);
    }

    [Fact]
    public async Task Client_base_role_is_forbidden()
    {
        var response = await ClientAs("Client", "acme").GetAsync("audit", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Requires_X_Role_header()
    {
        var response = await factory.CreateClient().GetAsync("audit", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
