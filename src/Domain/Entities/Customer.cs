using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Customer : SoftDeletableEntity
    {
        public Customer()
        {
        }

        public Customer(Guid organizationId, string name, string document, string email,
            string phone, Guid createdByUserId, CustomerTypesEnum type, CustomerStatusEnum status)
        {
            OrganizationId = organizationId;
            Name = name;
            Document = document;
            Email = email;
            Phone = phone;
            CreatedByUserId = createdByUserId;
            Type = type;
            Status = status;
        }

        public Guid OrganizationId { get; private set; }
        public virtual Organization Organization { get; private set; } = null!;
        public string Name { get; private set; } = null!;
        public string Document { get; private set; } = null!;
        public string Email { get; private set; } = null!;
        public string Phone { get; private set; } = null!;
        public string? Website { get; private set; }
        public Guid CreatedByUserId { get; private set; }
        public CustomerTypesEnum Type { get; private set; }
        public CustomerStatusEnum Status { get; private set; }
    }
}
