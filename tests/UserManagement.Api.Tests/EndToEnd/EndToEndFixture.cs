using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.Keycloak;
using Testcontainers.PostgreSql;
using UserManagement.Infrastructure.Audit;

namespace UserManagement.Api.Tests.EndToEnd;

/// <summary>
/// Hosts the real Api pipeline (Program) against real Keycloak + Postgres containers, no fakes —
/// used by task 9's full-stack union/isolation tests. Shared per test class via IClassFixture.
/// </summary>
public sealed class EndToEndFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly KeycloakContainer _keycloak = new KeycloakBuilder("quay.io/keycloak/keycloak:26.0")
        .WithRealm(Path.Combine(AppContext.BaseDirectory, "Keycloak", "realm-export.json"))
        .Build();

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();
    private HttpClient _keycloakHttp = null!;

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_keycloak.StartAsync(), _postgres.StartAsync());
        _keycloakHttp = new HttpClient { BaseAddress = new Uri(_keycloak.GetBaseAddress()) };

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Keycloak:BaseUrl"] = _keycloak.GetBaseAddress(),
                ["Keycloak:Realm"] = "test",
                ["Keycloak:AdminClientId"] = "admin-service",
                ["Keycloak:AdminClientSecret"] = "admin-secret",
                ["ConnectionStrings:AuditDb"] = _postgres.GetConnectionString(),
            });
        });
    }

    public HttpClient ClientAs(string role, string? clientId = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Role", role);
        if (clientId is not null)
        {
            client.DefaultRequestHeaders.Add("X-Client-Id", clientId);
        }

        return client;
    }

    public HttpClient ClientForApp(string appClientId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Client-Id", appClientId);
        return client;
    }

    /// <summary>Test-only username-to-id resolver, mirrors KeycloakContainerFixture's helper.</summary>
    public async Task<string> GetUserIdAsync(string username, CancellationToken cancellationToken)
    {
        var token = await GetAdminTokenAsync(cancellationToken);

        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"admin/realms/test/users?username={Uri.EscapeDataString(username)}&exact=true");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _keycloakHttp.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var users = await response.Content.ReadFromJsonAsync<List<UserRepresentation>>(cancellationToken: cancellationToken);
        return users?.FirstOrDefault()?.Id
            ?? throw new InvalidOperationException($"No Keycloak user found with username '{username}'.");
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

        using var response = await _keycloakHttp.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken);
        return token?.AccessToken ?? throw new InvalidOperationException("Empty token response.");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _keycloakHttp.Dispose();
        await _keycloak.DisposeAsync();
        await _postgres.DisposeAsync();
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
