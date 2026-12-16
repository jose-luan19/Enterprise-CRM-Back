using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Task : BaseEntity
    {
        public required Guid OrganizationId { get; set; }
        public virtual Organization Organization { get; set; } = null!;
        public required string Title { get; set; }
        public string? Description { get; set; }
        public Guid? AssignedToUserId { get; set; }
        public Guid? RelatedCustomerId { get; set; }
        public virtual Customer? RelatedCustomer { get; set; }
        public Guid? RelatedOpportunityId { get; set; }
        public virtual Opportunity? RelatedOpportunity { get; set; }
        public DateTime? DueDate { get; set; }
        public required TaskStatusEnum Status { get; set; }
        public required TaskPriorityEnum Priority { get; set; }
        public DateTime? CompletedAt { get; set; }
    }
}
