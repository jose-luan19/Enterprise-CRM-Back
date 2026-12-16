using Domain.Interfaces;

namespace Domain.Entities.AbstractEntities;

public abstract class SoftDeletableEntity : BaseEntity, ISoftDeletable
{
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
