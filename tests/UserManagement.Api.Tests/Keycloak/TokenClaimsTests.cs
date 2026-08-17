using System.Text;
using System.Text.Json;

namespace UserManagement.Api.Tests.Keycloak;

/// <summary>
/// Story 11: a consuming app should find its effective client-roles already in the user's token,
/// so it can gate UI without a call per page load. These tests assert on a real access token
/// issued by real Keycloak for the realm export we ship — they verify configuration, not app code,
/// which is exactly the part nothing else covers.
/// </summary>
public sealed class TokenClaimsTests(KeycloakContainerFixture fixture) : IClassFixture<KeycloakContainerFixture>
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_token_carries_the_users_group_derived_client_roles_for_the_requesting_app()
    {
        var token = await fixture.GetUserTokenAsync("alice", "alice", "clm-app", "clm-secret", Ct);

        var roles = ClientRolesIn(token, "clm-app");

        // alice is in /team-a, which grants feature-a on clm-app.
        Assert.Contains("feature-a", roles);
    }

    [Fact]
    public async Task The_token_never_carries_another_apps_client_roles()
    {
        // Give alice an other-app grant through a custom role, so a leak would be visible.
        var role = await fixture.Client.CreateCompositeRoleAsync(
            "token-isolation-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] }, Ct);
        await fixture.Client.AssignClientRolesToRoleAsync(role.Id, "other-app", ["other-feature"], Ct);

        var userId = await fixture.GetUserIdAsync("alice", Ct);
        await fixture.Client.AssignRoleToUserAsync(userId, role.Id, Ct);

        try
        {
            var token = await fixture.GetUserTokenAsync("alice", "alice", "clm-app", "clm-secret", Ct);

            Assert.DoesNotContain("other-feature", ClientRolesIn(token, "clm-app"));
            Assert.Empty(ClientRolesIn(token, "other-app"));
        }
        finally
        {
            await fixture.Client.RemoveRoleFromUserAsync(userId, role.Id, Ct);
            await fixture.Client.DeleteRoleAsync(role.Id, Ct);
        }
    }

    [Fact]
    public async Task The_token_claim_agrees_with_the_live_effective_roles_lookup()
    {
        var userId = await fixture.GetUserIdAsync("alice", Ct);

        // Grant a second clm-app feature via a custom role, so the union of both mechanisms is in play.
        var role = await fixture.Client.CreateCompositeRoleAsync(
            "token-union-role", new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["global"] }, Ct);
        await fixture.Client.AssignClientRolesToRoleAsync(role.Id, "clm-app", ["feature-b"], Ct);
        await fixture.Client.AssignRoleToUserAsync(userId, role.Id, Ct);

        try
        {
            var token = await fixture.GetUserTokenAsync("alice", "alice", "clm-app", "clm-secret", Ct);
            var live = await fixture.Client.GetEffectiveClientRolesAsync("clm-app", userId, Ct);

            Assert.Equal(["feature-a", "feature-b"], live.OrderBy(r => r));
            Assert.Equal(live.OrderBy(r => r), ClientRolesIn(token, "clm-app").OrderBy(r => r));
        }
        finally
        {
            await fixture.Client.RemoveRoleFromUserAsync(userId, role.Id, Ct);
            await fixture.Client.DeleteRoleAsync(role.Id, Ct);
        }
    }

    /// <summary>Reads resource_access.{client}.roles out of the JWT payload, without verifying the signature (not what's under test).</summary>
    private static IReadOnlyList<string> ClientRolesIn(string accessToken, string clientId)
    {
        var payload = accessToken.Split('.')[1];
        var padded = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        using var document = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(padded.Replace('-', '+').Replace('_', '/'))));

        if (!document.RootElement.TryGetProperty("resource_access", out var resourceAccess)
            || !resourceAccess.TryGetProperty(clientId, out var client)
            || !client.TryGetProperty("roles", out var roles))
        {
            return [];
        }

        return [.. roles.EnumerateArray().Select(r => r.GetString()!)];
    }
}
