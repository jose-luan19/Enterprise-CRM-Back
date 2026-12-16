namespace Domain.Interfaces;

public interface ISoftDeletable
{
    bool IsDeleted { get; }
    DateTime? DeletedAt { get; }
    Guid? DeletedByUserId { get; }

    void SoftDelete(DateTime deletedAtUtc, Guid? deletedByUserId);
    void Restore();
}
