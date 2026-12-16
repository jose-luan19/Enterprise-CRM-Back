using Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskEntity = Domain.Entities.Task;


namespace Infrastructure.Persistence.Configurations;

public sealed class TaskConfiguration : IEntityTypeConfiguration<TaskEntity>
{
    public void Configure(EntityTypeBuilder<TaskEntity> builder)
    {
        builder.ToTable(nameof(TaskEntity));
        builder.HasKey(task => task.Id);

        builder.HasIndex(task => new { task.OrganizationId, task.IsDeleted });

        builder.Property(task => task.IsDeleted)
            .HasDefaultValue(false);

        builder.HasOne(task => task.Organization)
            .WithMany()
            .HasForeignKey(task => task.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(task => task.RelatedCustomer)
            .WithMany()
            .HasForeignKey(task => task.RelatedCustomerId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(task => task.RelatedOpportunity)
            .WithMany()
            .HasForeignKey(task => task.RelatedOpportunityId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(task => task.AssignedToUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
