using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public sealed class PipelineStageConfiguration : IEntityTypeConfiguration<PipelineStage>
{
    public void Configure(EntityTypeBuilder<PipelineStage> builder)
    {
        builder.ToTable(nameof(PipelineStage));
        builder.HasKey(pipelineStage => pipelineStage.Id);

        builder.HasOne(pipelineStage => pipelineStage.Organization)
            .WithMany()
            .HasForeignKey(pipelineStage => pipelineStage.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
