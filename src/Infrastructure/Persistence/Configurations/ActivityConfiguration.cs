using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("Activities", "crm");
        builder.HasKey(activity => activity.Id);

        builder.Property(activity => activity.Type).HasConversion<int>().IsRequired();
        builder.Property(activity => activity.Subject).HasMaxLength(200).IsRequired();
        builder.Property(activity => activity.Description).HasMaxLength(4000);
        builder.Property(activity => activity.OccurredAt).IsRequired();
        builder.Property(activity => activity.UserId).IsRequired();
        builder.HasIndex(activity => new { activity.OrganizationId, activity.OccurredAt })
            .HasDatabaseName("IX_Activities_OrganizationId_OccurredAt");

        builder.HasOne(activity => activity.Organization)
            .WithMany()
            .HasForeignKey(activity => activity.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(activity => activity.Customer)
            .WithMany()
            .HasForeignKey(activity => new { activity.OrganizationId, activity.CustomerId })
            .HasPrincipalKey(customer => new { customer.OrganizationId, customer.Id })
            .OnDelete(DeleteBehavior.ClientNoAction);
        builder.HasOne(activity => activity.Opportunity)
            .WithMany()
            .HasForeignKey(activity => new { activity.OrganizationId, activity.OpportunityId })
            .HasPrincipalKey(opportunity => new { opportunity.OrganizationId, opportunity.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(activity => activity.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
