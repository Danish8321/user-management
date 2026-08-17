using Microsoft.EntityFrameworkCore;
using UserManagement.Api.Auth;
using UserManagement.Domain.Audit;
using UserManagement.Infrastructure.Audit;
using UserManagement.Infrastructure.Keycloak;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.Configure<KeycloakOptions>(builder.Configuration.GetSection(KeycloakOptions.SectionName));
builder.Services.AddHttpClient<IKeycloakAdminClient, KeycloakAdminClient>();
builder.Services.AddScoped<ActingUserAccessor>();
builder.Services.AddScoped<IActingUserAccessor>(sp => sp.GetRequiredService<ActingUserAccessor>());

builder.Services.AddDbContext<AuditDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("AuditDb")
        ?? Environment.GetEnvironmentVariable("AUDIT_DB_CONNECTION")
        ?? throw new InvalidOperationException("No audit DB connection string configured (ConnectionStrings:AuditDb or AUDIT_DB_CONNECTION).")));
builder.Services.AddScoped<IAuditLogger, EfAuditLogger>();
builder.Services.AddScoped<IAuditReader, EfAuditReader>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Stub caller-identity middleware: reads trusted X-Role/X-Client-Id headers into IActingUserAccessor.
// Replace with real Keycloak JWT bearer auth in a follow-up task.
app.UseMiddleware<ActingUserMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.Run();

/// <summary>Entry point partial, exposed so <c>WebApplicationFactory&lt;Program&gt;</c> can host it in tests.</summary>
public partial class Program;
