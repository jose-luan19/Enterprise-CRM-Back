using Domain.Entities.AbstractEntities;

namespace Infrastructure.Identity.Models
{
    public class RefreshToken : BaseEntity
    {
        public RefreshToken()
        {
        }

        public RefreshToken(Guid userId, string tokenHash, DateTime expiresAtUtc)
        {
            UserId = userId;
            TokenHash = tokenHash;
            ExpiresAt = expiresAtUtc;
        }

        public Guid UserId { get; private set; }
        public string TokenHash { get; private set; } = null!;
        public DateTime ExpiresAt { get; private set; }
        public DateTime? RevokedAt { get; private set; }
        public string? ReplacedByTokenHash { get; private set; }
    }
}
