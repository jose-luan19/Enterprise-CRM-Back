using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OrganizationInvitationConfiguration : IEntityTypeConfiguration<OrganizationInvitation>
{
    public void Configure(EntityTypeBuilder<OrganizationInvitation> builder)
    {
        builder.ToTable("OrganizationInvitations", "crm");
        builder.HasKey(invitation => invitation.Id);

        builder.Property(invitation => invitation.OrganizationRoleId)
            .HasConversion<int>()
            .IsRequired();
        builder.Property(invitation => invitation.CreatedByUserId).IsRequired();
        builder.Property(invitation => invitation.Email)
            .HasMaxLength(320)
            .IsRequired();
        builder.Property(invitation => invitation.NormalizedEmail)
            .HasMaxLength(320)
            .IsRequired();
        builder.Property(invitation => invitation.TokenHash)
            .HasMaxLength(128)
            .IsRequired();
        builder.Property(invitation => invitation.ExpiresAt).IsRequired();
        builder.Property(invitation => invitation.AcceptedAt).IsRequired(false);
        builder.Property(invitation => invitation.ConcurrencyVersion)
            .IsConcurrencyToken()
            .IsRequired();
        builder.Property(invitation => invitation.Status)
            .HasConversion<int>()
            .HasSentinel(InvitationStatusEnum.Pending)
            .HasDefaultValue(InvitationStatusEnum.Pending)
            .IsRequired();

        builder.HasIndex(invitation => invitation.TokenHash)
            .IsUnique()
            .HasDatabaseName("UX_OrganizationInvitations_TokenHash");
        builder.HasIndex(invitation => new { invitation.OrganizationId, invitation.NormalizedEmail })
            .IsUnique()
            .HasFilter("[Status] = 1")
            .HasDatabaseName("UX_OrganizationInvitations_PendingEmail");
        builder.HasIndex(invitation => new
            {
                invitation.OrganizationId,
                invitation.Status,
                invitation.ExpiresAt
            })
            .HasDatabaseName("IX_OrganizationInvitations_Status_ExpiresAt");

        builder.HasOne(invitation => invitation.Organization)
            .WithMany()
            .HasForeignKey(invitation => invitation.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(invitation => invitation.OrganizationRole)
            .WithMany()
            .HasForeignKey(invitation => invitation.OrganizationRoleId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(invitation => invitation.CreatedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
