using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Opportunity : SoftDeletableEntity
    {
        public Opportunity()
        {
        }

        public Opportunity(Guid organizationId, Guid customerId, Guid pipelineStageId,
            string title, string currency, OpportunityStatusEnum status)
        {
            OrganizationId = organizationId;
            CustomerId = customerId;
            PipelineStageId = pipelineStageId;
            Title = title;
            Currency = currency;
            Status = status;
        }

        public Guid OrganizationId { get; private set; }
        public virtual Organization Organization { get; private set; } = null!;
        public Guid CustomerId { get; private set; }
        public virtual Customer Customer { get; private set; } = null!;
        public Guid? ContactId { get; private set; }
        public Guid PipelineStageId { get; private set; }
        public virtual PipelineStage PipelineStage { get; private set; } = null!;
        public Guid? AssignedToUserId { get; private set; }
        public string Title { get; private set; } = null!;
        public string? Description { get; private set; }
        public decimal Amount { get; private set; }
        public string Currency { get; private set; } = null!;
        public OpportunityStatusEnum Status { get; private set; }
        public DateOnly? ExpectedClosingDate { get; private set; }
        public DateTime? ClosedAt { get; private set; }
    }
}
