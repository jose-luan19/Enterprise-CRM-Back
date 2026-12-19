using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs", "crm", table => table.HasCheckConstraint(
            "CK_AuditLogs_ActorType_UserId",
            "([ActorType] = 1 AND [UserId] IS NOT NULL) OR ([ActorType] = 2 AND [UserId] IS NULL)"));
        builder.HasKey(auditLog => auditLog.Id);

        builder.Property(auditLog => auditLog.ActorType).HasConversion<int>().IsRequired();
        builder.Property(auditLog => auditLog.EntityName).HasMaxLength(128).IsRequired();
        builder.Property(auditLog => auditLog.Action).HasMaxLength(64).IsRequired();
        builder.Property(auditLog => auditLog.UserId).IsRequired(false);
        builder.Property(auditLog => auditLog.CorrelationId).IsRequired(false);
        builder.HasIndex(auditLog => new { auditLog.OrganizationId, auditLog.CreatedAt })
            .HasDatabaseName("IX_AuditLogs_OrganizationId_CreatedAt");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(auditLog => auditLog.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(auditLog => auditLog.Organization)
            .WithMany()
            .HasForeignKey(auditLog => auditLog.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
