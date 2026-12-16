using Domain.Entities.AbstractEntities;
using Domain.Enums;
using Domain.Interfaces;

namespace Domain.Entities
{
    public class Customer : ActivatableEntity, ISoftDeletable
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
        public bool IsDeleted { get; private set; }
        public DateTime? DeletedAt { get; private set; }
        public Guid? DeletedByUserId { get; private set; }

        public void SoftDelete(DateTime deletedAtUtc, Guid? deletedByUserId)
        {
            if (IsDeleted)
            {
                return;
            }

            IsDeleted = true;
            DeletedAt = deletedAtUtc;
            DeletedByUserId = deletedByUserId;
            UpdatedAt = deletedAtUtc;
        }

        public void Restore()
        {
            if (!IsDeleted)
            {
                return;
            }

            IsDeleted = false;
            DeletedAt = null;
            DeletedByUserId = null;
        }
    }
}
