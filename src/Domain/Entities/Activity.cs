using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Activity : BaseEntity
    {
        public Guid OrganizationId { get; private set; }
        public virtual Organization Organization { get; private set; } = null!;
        public Guid CustomerId { get; private set; }
        public virtual Customer Customer { get; private set; } = null!;
        public Guid? OpportunityId { get; private set; }
        public virtual Opportunity? Opportunity { get; private set; }
        public Guid? UserId { get; private set; }
        public ActivityTypesEnum Type { get; private set; }
        public string Subject { get; private set; } = null!;
        public string? Description { get; private set; }
        public DateTime OccurredAt { get; private set; }
    }
}
