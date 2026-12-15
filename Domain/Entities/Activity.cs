using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Activity : BaseEntity
    {
        public required Guid OrganizationId { get; set; }
        public virtual Organization Organization { get; set; } = null!;
        public required Guid CustomerId { get; set; }
        public virtual Customer Customer { get; set; } = null!;
        public Guid? OpportunityId { get; set; }
        public virtual Opportunity? Opportunity { get; set; }
        public required Guid UserId { get; set; }
        public required ActivityTypesEnum Type { get; set; }
        public required string Subject { get; set; }
        public string? Description { get; set; }
        public required DateTime OccurredAt { get; set; }
    }
}
