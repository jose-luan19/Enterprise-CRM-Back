using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable(nameof(Activity));
        builder.HasKey(activity => activity.Id);

        builder.HasOne(activity => activity.Organization)
            .WithMany()
            .HasForeignKey(activity => activity.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(activity => activity.Customer)
            .WithMany()
            .HasForeignKey(activity => activity.CustomerId)
            .OnDelete(DeleteBehavior.ClientNoAction);

        builder.HasOne(activity => activity.Opportunity)
            .WithMany()
            .HasForeignKey(activity => activity.OpportunityId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Infrastructure.Identity.ApplicationUser>()
            .WithMany()
            .HasForeignKey(activity => activity.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
