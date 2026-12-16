using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OrganizationInvitationConfiguration : IEntityTypeConfiguration<OrganizationInvitation>
{
    public void Configure(EntityTypeBuilder<OrganizationInvitation> builder)
    {
        builder.ToTable(nameof(OrganizationInvitation));
        builder.HasKey(organizationInvitation => organizationInvitation.Id);

        builder.HasIndex(organizationInvitation => new
            {
                organizationInvitation.OrganizationId,
                organizationInvitation.Status
            });

        builder.Property(organizationInvitation => organizationInvitation.Status)
            .HasDefaultValue(Domain.Enums.InvitationStatusEnum.Pending);

        builder.HasOne(organizationInvitation => organizationInvitation.Organization)
            .WithMany()
            .HasForeignKey(organizationInvitation => organizationInvitation.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
