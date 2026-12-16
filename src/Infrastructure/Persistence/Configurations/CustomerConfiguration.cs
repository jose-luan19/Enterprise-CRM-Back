using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable(nameof(Customer));
        builder.HasKey(customer => customer.Id);

        builder.HasIndex(customer => new { customer.OrganizationId, customer.IsDeleted });

        builder.Property(customer => customer.IsDeleted)
            .HasDefaultValue(false);

        builder.HasOne(customer => customer.Organization)
            .WithMany()
            .HasForeignKey(customer => customer.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Infrastructure.Identity.ApplicationUser>()
            .WithMany()
            .HasForeignKey(customer => customer.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Infrastructure.Identity.ApplicationUser>()
            .WithMany()
            .HasForeignKey(customer => customer.DeletedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
