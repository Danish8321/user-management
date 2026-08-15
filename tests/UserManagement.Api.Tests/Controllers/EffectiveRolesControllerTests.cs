using System.Net;
using System.Net.Http.Json;

namespace UserManagement.Api.Tests.Controllers;

public sealed class EffectiveRolesControllerTests : IClassFixture<GroupsApiFactory>
{
    private readonly GroupsApiFactory _factory;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public EffectiveRolesControllerTests(GroupsApiFactory factory) => _factory = factory;

    private HttpClient ClientAs(string clientId)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Client-Id", clientId);
        return client;
    }

    [Fact]
    public async Task Same_app_caller_gets_the_effective_roles()
    {
        _factory.Keycloak.EffectiveRoles["clm-app:user-1"] = ["feature-a", "feature-b"];
        var client = ClientAs("clm-app");

        var response = await client.GetAsync("apps/clm-app/users/user-1/effective-roles", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var roles = await response.Content.ReadFromJsonAsync<IReadOnlyList<string>>(Ct);
        Assert.Equal(["feature-a", "feature-b"], roles);
    }

    [Fact]
    public async Task Cross_app_caller_is_rejected_and_never_receives_the_other_apps_roles()
    {
        _factory.Keycloak.EffectiveRoles["clm-app:user-1"] = ["feature-a"];
        var client = ClientAs("other-app");

        var response = await client.GetAsync("apps/clm-app/users/user-1/effective-roles", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("feature-a", body);
    }

    [Fact]
    public async Task Missing_X_Client_Id_is_rejected()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("apps/clm-app/users/user-1/effective-roles", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
