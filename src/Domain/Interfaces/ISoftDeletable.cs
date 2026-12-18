namespace Domain.Interfaces;

public interface ISoftDeletable
{
    bool IsDeleted { get; }
    DateTime? DeletedAt { get; }
    Guid? DeletedByUserId { get; }

    void SoftDelete(Guid? deletedByUserId);
    void Restore();
}
