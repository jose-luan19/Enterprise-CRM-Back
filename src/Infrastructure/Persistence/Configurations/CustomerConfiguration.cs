using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers", "crm");
        builder.HasKey(customer => customer.Id);
        builder.HasAlternateKey(customer => new { customer.OrganizationId, customer.Id });

        builder.Property(customer => customer.Name).HasMaxLength(200).IsRequired();
        builder.Property(customer => customer.Document).HasMaxLength(32).IsRequired();
        builder.Property(customer => customer.Email).HasMaxLength(320).IsRequired();
        builder.Property(customer => customer.Phone).HasMaxLength(32).IsRequired();
        builder.Property(customer => customer.Website).HasMaxLength(2048);
        builder.Property(customer => customer.Type).HasConversion<int>().IsRequired();
        builder.Property(customer => customer.Status).HasConversion<int>().IsRequired();
        builder.Property(customer => customer.IsDeleted).HasDefaultValue(false);

        builder.HasIndex(customer => new { customer.OrganizationId, customer.IsDeleted })
            .HasDatabaseName("IX_Customers_OrganizationId_IsDeleted");

        builder.HasOne(customer => customer.Organization)
            .WithMany()
            .HasForeignKey(customer => customer.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Infrastructure.Identity.Models.ApplicationUser>()
            .WithMany()
            .HasForeignKey(customer => customer.CreatedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Infrastructure.Identity.Models.ApplicationUser>()
            .WithMany()
            .HasForeignKey(customer => customer.DeletedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
