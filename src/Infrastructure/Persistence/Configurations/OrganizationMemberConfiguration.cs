using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OrganizationMemberConfiguration : IEntityTypeConfiguration<OrganizationMember>
{
    public void Configure(EntityTypeBuilder<OrganizationMember> builder)
    {
        builder.ToTable("OrganizationMembers", "crm");
        builder.HasKey(member => member.Id);

        builder.Property(member => member.Status)
            .HasConversion<int>()
            .HasSentinel(MembershipStatusEnum.Pending)
            .HasDefaultValue(MembershipStatusEnum.Pending)
            .IsRequired();
        builder.Property(member => member.OrganizationRoleId)
            .HasConversion<int>()
            .IsRequired();
        builder.Property(member => member.JoinedAt).IsRequired(false);

        builder.HasIndex(member => new { member.OrganizationId, member.UserId })
            .IsUnique()
            .HasDatabaseName("UX_OrganizationMembers_OrganizationId_UserId");

        builder.HasOne(member => member.Organization)
            .WithMany()
            .HasForeignKey(member => member.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(member => member.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(member => member.OrganizationRole)
            .WithMany()
            .HasForeignKey(member => member.OrganizationRoleId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
