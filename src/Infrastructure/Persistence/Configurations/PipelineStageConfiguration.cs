using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class PipelineStageConfiguration : IEntityTypeConfiguration<PipelineStage>
{
    public void Configure(EntityTypeBuilder<PipelineStage> builder)
    {
        builder.ToTable("PipelineStages", "crm");
        builder.HasKey(stage => stage.Id);
        builder.HasAlternateKey(stage => new { stage.OrganizationId, stage.Id });

        builder.Property(stage => stage.Name).HasMaxLength(100).IsRequired();
        builder.Property(stage => stage.DisplayOrder).IsRequired();
        builder.Property(stage => stage.IsActive).HasDefaultValue(true).IsRequired();
        builder.HasIndex(stage => new { stage.OrganizationId, stage.DisplayOrder })
            .HasDatabaseName("IX_PipelineStages_OrganizationId_DisplayOrder");

        builder.HasOne(stage => stage.Organization)
            .WithMany()
            .HasForeignKey(stage => stage.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
