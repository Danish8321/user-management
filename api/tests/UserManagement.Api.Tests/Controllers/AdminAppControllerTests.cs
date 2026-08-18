using System.Net;
using System.Net.Http.Json;
using UserManagement.Api.Dtos;
using UserManagement.Domain.Roles;

namespace UserManagement.Api.Tests.Controllers;

public sealed class AdminAppControllerTests : IClassFixture<GroupsApiFactory>
{
    private readonly GroupsApiFactory _factory;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public AdminAppControllerTests(GroupsApiFactory factory) => _factory = factory;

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
    public async Task Any_authenticated_admin_can_read_the_admin_app_permission_catalog()
    {
        var response = await ClientAs("ClientAdmin", "acme").GetAsync("admin-app/permissions", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AdminAppPermissionsResponse>(Ct);
        Assert.Equal("user-management-app", body!.ClientId);
        Assert.Equal(AdminAppPermissions.All, body.Permissions);
    }
}
