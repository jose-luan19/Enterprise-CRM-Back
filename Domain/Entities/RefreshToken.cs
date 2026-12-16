using Domain.Entities.AbstractEntities;

namespace Domain.Entities
{
    public class RefreshToken : BaseEntity
    {
        public required Guid UserId { get; set; }
        public required string TokenHash { get; set; }
        public required DateTime ExpiresAt { get; set; }
        public DateTime? RevokedAt { get; set; }
        public string? ReplacedByTokenHash { get; set; }
    }
}
