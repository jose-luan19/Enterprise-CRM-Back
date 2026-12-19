using Infrastructure.Identity.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskEntity = Domain.Entities.Task;

namespace Infrastructure.Persistence.Configurations;

public sealed class TaskConfiguration : IEntityTypeConfiguration<TaskEntity>
{
    public void Configure(EntityTypeBuilder<TaskEntity> builder)
    {
        builder.ToTable("Tasks", "crm");
        builder.HasKey(task => task.Id);

        builder.Property(task => task.Title).HasMaxLength(200).IsRequired();
        builder.Property(task => task.Description).HasMaxLength(4000);
        builder.Property(task => task.Status).HasConversion<int>().IsRequired();
        builder.Property(task => task.Priority).HasConversion<int>().IsRequired();
        builder.Property(task => task.IsDeleted).HasDefaultValue(false);
        builder.HasIndex(task => new { task.OrganizationId, task.IsDeleted })
            .HasDatabaseName("IX_Tasks_OrganizationId_IsDeleted");

        builder.HasOne(task => task.Organization)
            .WithMany()
            .HasForeignKey(task => task.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(task => task.RelatedCustomer)
            .WithMany()
            .HasForeignKey(task => new { task.OrganizationId, task.RelatedCustomerId })
            .HasPrincipalKey(customer => new { customer.OrganizationId, customer.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(task => task.RelatedOpportunity)
            .WithMany()
            .HasForeignKey(task => new { task.OrganizationId, task.RelatedOpportunityId })
            .HasPrincipalKey(opportunity => new { opportunity.OrganizationId, opportunity.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(task => task.AssignedToUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(task => task.DeletedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
