using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities
{
    public class Organization : BaseEntity
    {
        private Organization()
        {
        }

        public Organization(string name, string document, string? slug)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentException.ThrowIfNullOrWhiteSpace(document);

            Name = name.Trim();
            Document = document.Trim();
            Slug = string.IsNullOrWhiteSpace(slug) ? null : slug.Trim();
        }

        public OrganizationStatusEnum Status { get; private set; } = OrganizationStatusEnum.Active;
        public string Name { get; private set; } = null!;
        public string? Slug { get; private set; }
        public string Document { get; private set; } = null!;

        public void Suspend()
        {
            if (Status == OrganizationStatusEnum.Closed)
            {
                throw new InvalidOperationException("A closed organization cannot be suspended.");
            }

            Status = OrganizationStatusEnum.Suspended;
        }

        public void Activate()
        {
            if (Status == OrganizationStatusEnum.Closed)
            {
                throw new InvalidOperationException("A closed organization cannot be activated.");
            }

            Status = OrganizationStatusEnum.Active;
        }

        public void Close() => Status = OrganizationStatusEnum.Closed;
    }
}
