using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Opportunity : BaseEntity
    {
        public required Guid OrganizationId { get; set; }
        public virtual Organization Organization { get; set; } = null!;
        public required Guid CustomerId { get; set; }
        public virtual Customer Customer { get; set; } = null!;
        public Guid? ContactId { get; set; }
        public required Guid PipelineStageId { get; set; }
        public virtual PipelineStage PipelineStage { get; set; } = null!;
        public Guid? AssignedToUserId { get; set; }
        public required string Title { get; set; }
        public string? Description { get; set; }
        public decimal Amount { get; set; }
        public required string Currency { get; set; }
        public required OpportunityStatusEnum Status { get; set; }
        public DateTime? ExpectedClosingDate { get; set; }
        public DateTime? ClosedAt { get; set; }
    }
}
