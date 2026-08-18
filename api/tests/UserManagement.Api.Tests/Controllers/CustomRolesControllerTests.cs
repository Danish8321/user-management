using System.Net;
using System.Net.Http.Json;
using UserManagement.Api.Dtos;
using UserManagement.Domain.Groups;
using UserManagement.Domain.Roles;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Tests.Controllers;

/// <summary>Reuses GroupsApiFactory — same fake IKeycloakAdminClient/IAuditLogger DI swap, different controller under test.</summary>
public sealed class CustomRolesControllerTests : IClassFixture<GroupsApiFactory>
{
    private readonly GroupsApiFactory _factory;
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public CustomRolesControllerTests(GroupsApiFactory factory)
    {
        _factory = factory;
        _factory.Keycloak.CustomRoles.Clear();
        _factory.Keycloak.RoleMembers.Clear();
        _factory.Keycloak.RoleClientRoles.Clear();
        _factory.Keycloak.UserBaseRoles.Clear();
    }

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
    public async Task Any_authenticated_admin_can_list_custom_roles()
    {
        _factory.Keycloak.CustomRoles["role-1"] = new KeycloakRole(
            "role-1", "auditors", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        var client = ClientAs("OperationAdmin");

        var response = await client.GetAsync("custom-roles", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<List<CustomRoleResponse>>(Ct);
        Assert.Equal("auditors", Assert.Single(body!).Name);
    }

    [Fact]
    public async Task OperationAdmin_can_create_an_org_wide_custom_role()
    {
        var client = ClientAs("OperationAdmin");

        var response = await client.PostAsJsonAsync(
            "custom-roles", new CreateCustomRoleRequest("auditors", ClientId: null), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CustomRoleResponse>(Ct);
        Assert.Equal("auditors", body!.Name);
        Assert.Null(body.ClientId);
    }

    [Fact]
    public async Task OperationAdmin_creating_a_custom_role_appends_an_audit_event()
    {
        var client = ClientAs("OperationAdmin");

        await client.PostAsJsonAsync("custom-roles", new CreateCustomRoleRequest("audited-role", ClientId: null), Ct);

        var logged = Assert.Single(_factory.Audit.LoggedEvents, e => e.Action == "CreateCustomRole" && e.After != null && e.After.Contains("audited-role"));
        Assert.StartsWith("OperationAdmin", logged.Actor);
    }

    [Fact]
    public async Task ClientAdmin_cannot_create_an_org_wide_custom_role()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "custom-roles", new CreateCustomRoleRequest("auditors", ClientId: null), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_can_create_a_custom_role_scoped_to_their_own_client()
    {
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "custom-roles", new CreateCustomRoleRequest("acme-auditors", ClientId: "acme"), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_cannot_delete_an_org_wide_custom_role()
    {
        _factory.Keycloak.CustomRoles["role-2"] = new KeycloakRole(
            "role-2", "org-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.DeleteAsync("custom-roles/role-2", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task OperationAdmin_can_assign_a_custom_role_to_a_user()
    {
        _factory.Keycloak.CustomRoles["role-3"] = new KeycloakRole(
            "role-3", "assignable", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        var client = ClientAs("OperationAdmin");

        var response = await client.PostAsJsonAsync(
            "custom-roles/role-3/assignments", new AssignRoleToUserRequest("user-1", "acme"), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ClientAdmin_cannot_assign_a_custom_role_to_another_clients_user()
    {
        _factory.Keycloak.CustomRoles["role-4"] = new KeycloakRole(
            "role-4", "acme-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["client:acme"] });
        var client = ClientAs("ClientAdmin", "acme");

        var response = await client.PostAsJsonAsync(
            "custom-roles/role-4/assignments", new AssignRoleToUserRequest("user-1", "other"), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Assigning_a_role_carrying_admin_permissions_to_a_Client_user_is_rejected()
    {
        _factory.Keycloak.CustomRoles["role-esc"] = new KeycloakRole(
            "role-esc", "powerful", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        _factory.Keycloak.RoleClientRoles["role-esc:user-management-app"] = [AdminAppPermissions.ManageGroups];
        _factory.Keycloak.UserBaseRoles["client-user"] = BaseRole.Client;

        var response = await ClientAs("OperationAdmin").PostAsJsonAsync(
            "custom-roles/role-esc/assignments", new AssignRoleToUserRequest("client-user", "acme"), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Assigning_the_same_role_to_a_ClientAdmin_is_allowed()
    {
        _factory.Keycloak.CustomRoles["role-ok"] = new KeycloakRole(
            "role-ok", "manage-groups-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        _factory.Keycloak.RoleClientRoles["role-ok:user-management-app"] = [AdminAppPermissions.ManageGroups];
        _factory.Keycloak.UserBaseRoles["client-admin-user"] = BaseRole.ClientAdmin;

        var response = await ClientAs("OperationAdmin").PostAsJsonAsync(
            "custom-roles/role-ok/assignments", new AssignRoleToUserRequest("client-admin-user", "acme"), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task An_org_wide_permission_is_rejected_even_for_a_ClientAdmin_assignee()
    {
        _factory.Keycloak.CustomRoles["role-org"] = new KeycloakRole(
            "role-org", "org-wide-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        _factory.Keycloak.RoleClientRoles["role-org:user-management-app"] = [AdminAppPermissions.ManageAllClients];
        _factory.Keycloak.UserBaseRoles["ca-user"] = BaseRole.ClientAdmin;

        var response = await ClientAs("OperationAdmin").PostAsJsonAsync(
            "custom-roles/role-org/assignments", new AssignRoleToUserRequest("ca-user", "acme"), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Widening_a_roles_admin_permissions_past_a_current_holders_ceiling_is_rejected()
    {
        _factory.Keycloak.CustomRoles["role-widen"] = new KeycloakRole(
            "role-widen", "held-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        _factory.Keycloak.RoleMembers["role-widen"] = [new KeycloakGroupMember("held-by-client", "carol")];
        _factory.Keycloak.UserBaseRoles["held-by-client"] = BaseRole.Client;

        var response = await ClientAs("OperationAdmin").PutAsJsonAsync(
            "custom-roles/role-widen/apps/user-management-app/features",
            new AssignRoleFeaturesRequest([AdminAppPermissions.ManageGroups]), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Assigning_consuming_app_features_is_unaffected_by_the_escalation_guard()
    {
        _factory.Keycloak.CustomRoles["role-feat"] = new KeycloakRole(
            "role-feat", "feature-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] });
        _factory.Keycloak.RoleMembers["role-feat"] = [new KeycloakGroupMember("held-by-client-2", "carol")];
        _factory.Keycloak.UserBaseRoles["held-by-client-2"] = BaseRole.Client;

        var response = await ClientAs("OperationAdmin").PutAsJsonAsync(
            "custom-roles/role-feat/apps/clm-app/features", new AssignRoleFeaturesRequest(["feature-a"]), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
