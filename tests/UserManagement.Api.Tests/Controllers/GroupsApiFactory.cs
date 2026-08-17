using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UserManagement.Domain.Audit;
using UserManagement.Infrastructure.Keycloak;

namespace UserManagement.Api.Tests.Controllers;

/// <summary>Hosts the real Api pipeline (routing, middleware, controller) with IKeycloakAdminClient/IAuditLogger swapped for fakes.</summary>
public sealed class GroupsApiFactory : WebApplicationFactory<Program>
{
    public FakeKeycloakAdminClient Keycloak { get; } = new();
    public FakeAuditLogger Audit { get; } = new();
    public FakeAuditReader AuditReader { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IKeycloakAdminClient>();
            services.AddSingleton<IKeycloakAdminClient>(Keycloak);
            services.RemoveAll<IAuditLogger>();
            services.AddSingleton<IAuditLogger>(Audit);
            services.RemoveAll<IAuditReader>();
            services.AddSingleton<IAuditReader>(AuditReader);
        });
    }
}
