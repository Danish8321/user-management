using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace UserManagement.Infrastructure.Audit;

/// <summary>
/// Design-time factory so <c>dotnet ef</c> (schema.sh) can create migrations without booting
/// the full Api host. Uses the AUDIT_DB_CONNECTION env var, same as the runtime wiring in
/// Program.cs, so migrations are generated against the same provider/connection shape.
/// </summary>
public sealed class AuditDbContextFactory : IDesignTimeDbContextFactory<AuditDbContext>
{
    public AuditDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("AUDIT_DB_CONNECTION")
            ?? "Host=localhost;Port=5433;Database=user_management_audit;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<AuditDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new AuditDbContext(options);
    }
}
