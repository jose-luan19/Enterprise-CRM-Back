using Domain.Entities.AbstractEntities;

namespace Domain.Entities
{
    public class PipelineStage : ActivatableEntity
    {
        public Guid OrganizationId { get; private set; }
        public virtual Organization Organization { get; private set; } = null!;
        public string Name { get; private set; } = null!;
        public int DisplayOrder { get; private set; }
    }
}
