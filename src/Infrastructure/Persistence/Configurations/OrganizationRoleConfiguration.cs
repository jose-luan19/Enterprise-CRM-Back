using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OrganizationRoleConfiguration : IEntityTypeConfiguration<OrganizationRole>
{
    public void Configure(EntityTypeBuilder<OrganizationRole> builder)
    {
        builder.ToTable("OrganizationRoles", "crm");
        builder.HasKey(role => role.Id);
        builder.Property(role => role.Id).HasConversion<int>();

        builder.Property(role => role.Code)
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(role => role.Name)
            .HasMaxLength(64)
            .IsRequired();
        builder.Property(role => role.Description)
            .HasMaxLength(256)
            .IsRequired();
        builder.Property(role => role.IsSystem).IsRequired();
        builder.Property(role => role.IsActive).IsRequired();
        builder.Property(role => role.DisplayOrder).IsRequired();

        builder.HasIndex(role => role.Code)
            .IsUnique()
            .HasDatabaseName("UX_OrganizationRoles_Code");

        builder.HasData(
            new
            {
                Id = OrganizationRoleTypeEnum.Owner,
                Code = OrganizationRoleCodes.Owner,
                Name = "Owner",
                Description = "Full control of the organization",
                IsSystem = true,
                IsActive = true,
                DisplayOrder = 1
            },
            new
            {
                Id = OrganizationRoleTypeEnum.Admin,
                Code = OrganizationRoleCodes.Admin,
                Name = "Admin",
                Description = "Organization administration",
                IsSystem = true,
                IsActive = true,
                DisplayOrder = 2
            },
            new
            {
                Id = OrganizationRoleTypeEnum.Manager,
                Code = OrganizationRoleCodes.Manager,
                Name = "Manager",
                Description = "Team management",
                IsSystem = true,
                IsActive = true,
                DisplayOrder = 3
            },
            new
            {
                Id = OrganizationRoleTypeEnum.Sales,
                Code = OrganizationRoleCodes.Sales,
                Name = "Sales",
                Description = "Sales operations",
                IsSystem = true,
                IsActive = true,
                DisplayOrder = 4
            },
            new
            {
                Id = OrganizationRoleTypeEnum.Viewer,
                Code = OrganizationRoleCodes.Viewer,
                Name = "Viewer",
                Description = "Read-only access",
                IsSystem = true,
                IsActive = true,
                DisplayOrder = 5
            });
    }
}
