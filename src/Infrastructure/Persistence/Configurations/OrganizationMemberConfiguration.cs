using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OrganizationMemberConfiguration : IEntityTypeConfiguration<OrganizationMember>
{
    public void Configure(EntityTypeBuilder<OrganizationMember> builder)
    {
        builder.ToTable(nameof(OrganizationMember));
        builder.HasKey(organizationMember => organizationMember.Id);
        builder.HasIndex(x => new
            {
                x.OrganizationId,
                x.UserId
            })
            .IsUnique();

        builder.HasOne(organizationMember => organizationMember.Organization)
            .WithMany()
            .HasForeignKey(organizationMember => organizationMember.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Infrastructure.Identity.ApplicationUser>()
            .WithMany()
            .HasForeignKey(organizationMember => organizationMember.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
