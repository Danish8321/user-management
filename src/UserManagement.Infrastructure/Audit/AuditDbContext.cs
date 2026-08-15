using Microsoft.EntityFrameworkCore;
using UserManagement.Domain.Audit;

namespace UserManagement.Infrastructure.Audit;

public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditEvent>(entity =>
        {
            entity.ToTable("audit_events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Actor).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Target).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(128);
            entity.Property(e => e.ClientId).HasMaxLength(128);
            entity.HasIndex(e => e.Timestamp);
        });
    }
}
