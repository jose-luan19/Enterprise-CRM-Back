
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

        builder.Property(member => member.JoinedAt)
            .IsRequired(false);

        builder.HasIndex(member => new { member.OrganizationId, member.UserId })
            .IsUnique()
            .HasDatabaseName("UX_OrganizationMembers_OrganizationId_UserId");

        // Índice para consultas gerais por usuário.
        builder.HasIndex(member => member.UserId)
            .HasDatabaseName("IX_OrganizationMembers_UserId");

        // Garante que o usuário tenha apenas uma associação OWNER não removida.
        builder.HasIndex(member => member.UserId)
            .IsUnique()
            .HasFilter(
                $"[OrganizationRoleId] = {(int)OrganizationRoleTypeEnum.Owner} " +
                $"AND [Status] <> {(int)MembershipStatusEnum.Removed}")
            .HasDatabaseName("UX_OrganizationMembers_UserId_Owner");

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
