using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Testcontainers.Keycloak;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Tests.Keycloak;

/// <summary>
/// Spins up a real Keycloak container once per test class, importing the "test" realm fixture
/// (clients clm-app/other-app + roles + groups team-a/team-b + user alice, see realm-export.json).
/// Shared across the tests in KeycloakAdminClientTests via IClassFixture.
/// </summary>
public sealed class KeycloakContainerFixture : IAsyncLifetime
{
    private const string Image = "quay.io/keycloak/keycloak:26.0";

    private KeycloakContainer? _container;
    private HttpClient _http = null!;

    public IKeycloakAdminClient Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _container = new KeycloakBuilder(Image)
            .WithRealm(Path.Combine(AppContext.BaseDirectory, "Keycloak", "realm-export.json"))
            .Build();

        await _container.StartAsync();

        _http = new HttpClient { BaseAddress = new Uri(_container.GetBaseAddress()) };

        var options = Options.Create(new KeycloakOptions
        {
            BaseUrl = _container.GetBaseAddress(),
            Realm = "test",
            AdminClientId = "admin-service",
            AdminClientSecret = "admin-secret",
        });

        Client = new KeycloakAdminClient(_http, options);
    }

    /// <summary>
    /// Test-only lookup, independent of IKeycloakAdminClient (which doesn't need a
    /// username-to-id resolver for its current seam) — used purely to arrange test state.
    /// </summary>
    public async Task<string> GetUserIdAsync(string username, CancellationToken cancellationToken)
    {
        var token = await GetAdminTokenAsync(cancellationToken);

        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"admin/realms/test/users?username={Uri.EscapeDataString(username)}&exact=true");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var users = await response.Content.ReadFromJsonAsync<List<UserRepresentation>>(cancellationToken: cancellationToken);
        return users?.FirstOrDefault()?.Id
            ?? throw new InvalidOperationException($"No Keycloak user found with username '{username}'.");
    }

    /// <summary>
    /// Test-only password-grant login, used to inspect what a real consuming app's token actually
    /// carries (story 11). Requires directAccessGrantsEnabled on the client in the realm export.
    /// </summary>
    public async Task<string> GetUserTokenAsync(
        string username, string password, string clientId, string clientSecret, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "realms/test/protocol/openid-connect/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["username"] = username,
                ["password"] = password,
            })
        };

        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            // Keycloak explains password-grant refusals in the body only; the status alone is unusable.
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"Password grant for '{username}' on '{clientId}' failed ({(int)response.StatusCode}): {error}");
        }

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken);
        return token?.AccessToken ?? throw new InvalidOperationException("Empty token response.");
    }

    private async Task<string> GetAdminTokenAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "realms/test/protocol/openid-connect/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = "admin-service",
                ["client_secret"] = "admin-secret",
            })
        };

        using var response = await _http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken);
        return token?.AccessToken ?? throw new InvalidOperationException("Empty token response.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    private sealed class TokenResponse
    {
        [JsonPropertyName("access_token")]
        public string? AccessToken { get; init; }
    }

    private sealed class UserRepresentation
    {
        public string? Id { get; init; }
    }
}
