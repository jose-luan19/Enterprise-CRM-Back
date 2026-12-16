using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class OpportunityConfiguration : IEntityTypeConfiguration<Opportunity>
{
    public void Configure(EntityTypeBuilder<Opportunity> builder)
    {
        builder.ToTable(nameof(Opportunity));
        builder.HasKey(opportunity => opportunity.Id);

        builder.HasIndex(opportunity => new { opportunity.OrganizationId, opportunity.IsDeleted });

        builder.Property(opportunity => opportunity.IsDeleted)
            .HasDefaultValue(false);

        builder.Property(x => x.Amount)
            .HasPrecision(18, 2);
        builder.Property(x => x.Currency)
            .HasMaxLength(3);

        builder.HasOne(opportunity => opportunity.Organization)
            .WithMany()
            .HasForeignKey(opportunity => opportunity.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(opportunity => opportunity.Customer)
            .WithMany()
            .HasForeignKey(opportunity => opportunity.CustomerId)
            .OnDelete(DeleteBehavior.ClientNoAction);

        builder.HasOne(opportunity => opportunity.PipelineStage)
            .WithMany()
            .HasForeignKey(opportunity => opportunity.PipelineStageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Infrastructure.Identity.ApplicationUser>()
            .WithMany()
            .HasForeignKey(opportunity => opportunity.AssignedToUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
