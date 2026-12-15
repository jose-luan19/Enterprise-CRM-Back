using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Customer : ActivatableEntity
    {
        public required Guid OrganizationId { get; set; }
        public virtual Organization Organization { get; set; } = null!;
        public required string Name { get; set; }
        public required string Document { get; set; }
        public required string Email { get; set; }
        public required string Phone { get; set; }
        public string? Website { get; set; }
        public required Guid CreatedByUserId { get; set; }
        public required CostumerTypesEnum Type { get; set; }
        public required CustomerStatusEnum Status { get; set; }
    }
}
