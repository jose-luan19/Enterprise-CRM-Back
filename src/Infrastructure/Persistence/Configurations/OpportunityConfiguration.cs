using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OpportunityConfiguration : IEntityTypeConfiguration<Opportunity>
{
    public void Configure(EntityTypeBuilder<Opportunity> builder)
    {
        builder.ToTable("Opportunities", "crm");
        builder.HasKey(opportunity => opportunity.Id);
        builder.HasAlternateKey(opportunity => new { opportunity.OrganizationId, opportunity.Id });

        builder.Property(opportunity => opportunity.Title).HasMaxLength(200).IsRequired();
        builder.Property(opportunity => opportunity.Description).HasMaxLength(4000);
        builder.Property(opportunity => opportunity.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(opportunity => opportunity.Currency).HasMaxLength(3).IsRequired();
        builder.Property(opportunity => opportunity.Status).HasConversion<int>().IsRequired();
        builder.Property(opportunity => opportunity.IsDeleted).HasDefaultValue(false);

        builder.HasIndex(opportunity => new { opportunity.OrganizationId, opportunity.IsDeleted })
            .HasDatabaseName("IX_Opportunities_OrganizationId_IsDeleted");

        builder.HasOne(opportunity => opportunity.Organization)
            .WithMany()
            .HasForeignKey(opportunity => opportunity.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(opportunity => opportunity.Customer)
            .WithMany()
            .HasForeignKey(opportunity => new { opportunity.OrganizationId, opportunity.CustomerId })
            .HasPrincipalKey(customer => new { customer.OrganizationId, customer.Id })
            .OnDelete(DeleteBehavior.ClientNoAction);
        builder.HasOne(opportunity => opportunity.PipelineStage)
            .WithMany()
            .HasForeignKey(opportunity => new { opportunity.OrganizationId, opportunity.PipelineStageId })
            .HasPrincipalKey(stage => new { stage.OrganizationId, stage.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(opportunity => opportunity.AssignedToUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(opportunity => opportunity.DeletedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
