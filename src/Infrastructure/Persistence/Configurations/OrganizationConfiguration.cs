using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.ToTable("Organizations", "crm");
        builder.HasKey(organization => organization.Id);

        builder.Property(organization => organization.Name)
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(organization => organization.Slug)
            .HasMaxLength(100);
        builder.Property(organization => organization.Document)
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(organization => organization.Status)
            .HasConversion<int>()
            .HasSentinel(OrganizationStatusEnum.Active)
            .HasDefaultValue(OrganizationStatusEnum.Active)
            .IsRequired();

        builder.HasIndex(organization => organization.Document)
            .IsUnique()
            .HasDatabaseName("UX_Organizations_Document");
        builder.HasIndex(organization => organization.Slug)
            .IsUnique()
            .HasFilter("[Slug] IS NOT NULL")
            .HasDatabaseName("UX_Organizations_Slug");
    }
}
