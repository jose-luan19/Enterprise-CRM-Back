using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Task : SoftDeletableEntity
    {
        public Task()
        {
        }

        public Task(Guid organizationId, string title, TaskStatusEnum status,
            TaskPriorityEnum priority)
        {
            OrganizationId = organizationId;
            Title = title;
            Status = status;
            Priority = priority;
        }

        public Guid OrganizationId { get; private set; }
        public virtual Organization Organization { get; private set; } = null!;
        public string Title { get; private set; } = null!;
        public string? Description { get; private set; }
        public Guid? AssignedToUserId { get; private set; }
        public Guid? RelatedCustomerId { get; private set; }
        public virtual Customer? RelatedCustomer { get; private set; }
        public Guid? RelatedOpportunityId { get; private set; }
        public virtual Opportunity? RelatedOpportunity { get; private set; }
        public DateOnly? DueDate { get; private set; }
        public TaskStatusEnum Status { get; private set; }
        public TaskPriorityEnum Priority { get; private set; }
        public DateTime? CompletedAt { get; private set; }
    }
}
