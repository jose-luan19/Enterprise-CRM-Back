using System.Security.Cryptography;
using System.Text;
using Domain.Entities.AbstractEntities;
using Domain.Enums;

namespace Domain.Entities;

public class OrganizationInvitation : BaseEntity
{
    public OrganizationInvitation()
    {
    }

    public OrganizationInvitation(
        Guid organizationId,
        Guid createdByUserId,
        OrganizationRoleTypeEnum organizationRoleId,
        string email,
        string token,
        DateTime expiresAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        if (!Enum.IsDefined(organizationRoleId))
        {
            throw new ArgumentOutOfRangeException(nameof(organizationRoleId));
        }
        if (expiresAtUtc <= DateTime.UtcNow)
        {
            throw new ArgumentOutOfRangeException(nameof(expiresAtUtc), "Invitation expiration must be in the future.");
        }

        OrganizationId = organizationId;
        CreatedByUserId = createdByUserId;
        OrganizationRoleId = organizationRoleId;
        Email = email.Trim();
        NormalizedEmail = Email.ToUpperInvariant();
        TokenHash = ComputeTokenHash(token);
        ExpiresAt = expiresAtUtc;
    }

    public Guid OrganizationId { get; private set; }
    public virtual Organization Organization { get; private set; } = null!;
    public Guid CreatedByUserId { get; private set; }
    public OrganizationRoleTypeEnum OrganizationRoleId { get; private set; }
    public virtual OrganizationRole OrganizationRole { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string NormalizedEmail { get; private set; } = null!;
    public string TokenHash { get; private set; } = null!;
    public DateTime ExpiresAt { get; private set; }
    public DateTime? AcceptedAt { get; private set; }
    public InvitationStatusEnum Status { get; private set; } = InvitationStatusEnum.Pending;
    public int ConcurrencyVersion { get; private set; }

    public static string ComputeTokenHash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    public bool HasValidToken(string token, DateTime utcNow)
    {
        if (Status != InvitationStatusEnum.Pending || utcNow >= ExpiresAt ||
            string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var suppliedHash = Convert.FromHexString(ComputeTokenHash(token));
        var expectedHash = Convert.FromHexString(TokenHash);
        return CryptographicOperations.FixedTimeEquals(suppliedHash, expectedHash);
    }

    public void Accept(string token, DateTime acceptedAtUtc)
    {
        EnsurePending();
        if (!HasValidToken(token, acceptedAtUtc) || acceptedAtUtc >= ExpiresAt)
        {
            throw new InvalidOperationException("The invitation token is invalid or expired.");
        }

        Status = InvitationStatusEnum.Accepted;
        AcceptedAt = acceptedAtUtc;
        ConcurrencyVersion++;
    }

    public void Expire()
    {
        EnsurePending();
        Status = InvitationStatusEnum.Expired;
        ConcurrencyVersion++;
    }

    public void Revoke()
    {
        EnsurePending();
        Status = InvitationStatusEnum.Revoked;
        ConcurrencyVersion++;
    }

    private void EnsurePending()
    {
        if (Status != InvitationStatusEnum.Pending)
        {
            throw new InvalidOperationException("Only pending invitations can be changed.");
        }
    }
}
