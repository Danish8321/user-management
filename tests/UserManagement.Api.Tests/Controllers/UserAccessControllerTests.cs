using System.Net;
using System.Net.Http.Json;
using UserManagement.Api.Dtos;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Tests.Controllers;

/// <summary>Reuses GroupsApiFactory — same fake IKeycloakAdminClient DI swap, different controller under test.</summary>
public sealed class UserAccessControllerTests : IClassFixture<GroupsApiFactory>
{
    private readonly GroupsApiFactory _factory;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public UserAccessControllerTests(GroupsApiFactory factory) => _factory = factory;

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
    public async Task Returns_the_users_groups_custom_roles_and_effective_roles_for_the_app()
    {
        var group = new KeycloakGroup("group-1", "team-a", "/team-a");
        _factory.Keycloak.Groups["clm-app"] = [group];
        _factory.Keycloak.UserGroups["user-1"] = [group];

        var role = new KeycloakRole("role-1", "auditors", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        _factory.Keycloak.UserRoles["user-1"] = [role];
        _factory.Keycloak.RoleClientRoles["role-1:clm-app"] = ["feature-a"];

        _factory.Keycloak.EffectiveRoles["clm-app:user-1"] = ["feature-a", "feature-b"];

        var client = ClientAs("OperationAdmin");

        var response = await client.GetAsync("apps/clm-app/users/user-1/access", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<UserAccessResponse>(Ct);
        Assert.Equal("team-a", Assert.Single(body!.Groups).Name);
        Assert.Equal("auditors", Assert.Single(body.CustomRoles).Name);
        Assert.Equal(["feature-a", "feature-b"], body.EffectiveRoles);
    }

    [Fact]
    public async Task Excludes_groups_and_custom_roles_that_grant_nothing_for_the_requested_app()
    {
        var otherAppGroup = new KeycloakGroup("group-2", "team-b", "/team-b");
        _factory.Keycloak.Groups["other-app"] = [otherAppGroup];
        _factory.Keycloak.UserGroups["user-2"] = [otherAppGroup];

        var role = new KeycloakRole("role-2", "other-app-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        _factory.Keycloak.UserRoles["user-2"] = [role];
        _factory.Keycloak.RoleClientRoles["role-2:other-app"] = ["other-feature"];

        var client = ClientAs("OperationAdmin");

        var response = await client.GetAsync("apps/clm-app/users/user-2/access", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<UserAccessResponse>(Ct);
        Assert.Empty(body!.Groups);
        Assert.Empty(body.CustomRoles);
    }

    [Fact]
    public async Task Requires_X_Role_header()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("apps/clm-app/users/user-1/access", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
