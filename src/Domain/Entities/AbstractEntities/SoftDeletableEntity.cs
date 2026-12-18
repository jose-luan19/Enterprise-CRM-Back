using Domain.Interfaces;

namespace Domain.Entities.AbstractEntities;

public abstract class SoftDeletableEntity : BaseEntity, ISoftDeletable
{
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedByUserId { get; private set; }

    public void SoftDelete(Guid? deletedByUserId)
    {
        if (IsDeleted)
        {
            return;
        }
        DateTime deletedAtUtc = DateTime.UtcNow;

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
        UpdatedAt = DateTime.UtcNow;
    }
}
