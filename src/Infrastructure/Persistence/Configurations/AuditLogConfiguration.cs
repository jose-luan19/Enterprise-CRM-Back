using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable(nameof(AuditLog), table => table.HasCheckConstraint(
            "CK_AuditLog_ActorType_UserId",
            "([ActorType] = 1 AND [UserId] IS NOT NULL) OR ([ActorType] = 2 AND [UserId] IS NULL)"));
        builder.HasKey(auditLog => auditLog.Id);
        builder.Property(auditLog => auditLog.UserId)
            .IsRequired(false);
        builder.Property(auditLog => auditLog.ActorType)
            .IsRequired();
        builder.Property(auditLog => auditLog.CorrelationId)
            .IsRequired(false);

        builder.HasOne<Infrastructure.Identity.ApplicationUser>()
            .WithMany()
            .HasForeignKey(auditLog => auditLog.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(auditLog => auditLog.Organization)
            .WithMany()
            .HasForeignKey(auditLog => auditLog.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
