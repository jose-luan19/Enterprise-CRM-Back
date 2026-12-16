using Domain.Entities.AbstractEntities;

namespace Domain.Entities
{
    public class PipelineStage : ActivatableEntity
    {
        public required Guid OrganizationId { get; set; }
        public virtual Organization Organization { get; set; } = null!;
        public required string Name { get; set; }
        public required int DisplayOrder { get; set; }
    }
}
