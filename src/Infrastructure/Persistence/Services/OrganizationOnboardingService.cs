using System.Data;
using System.Security.Cryptography;
using Application.Exceptions;
using Application.Interfaces.Context;
using Application.Interfaces.Services;
using Application.Models;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Authorization.Policies;
using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Services;

public sealed class OrganizationOnboardingService : IOrganizationOnboardingService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserContext _currentUserContext;

    public OrganizationOnboardingService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        ICurrentUserContext currentUserContext)
    {
        _context = context;
        _userManager = userManager;
        _currentUserContext = currentUserContext;
    }

    public async Task<Organization> CreateOrganizationAsync(
        Guid ownerUserId,
        string name,
        string document,
        string? slug,
        CancellationToken cancellationToken)
    {
        if (ownerUserId == Guid.Empty)
        {
            throw new ArgumentException("Owner user ID must not be empty.", nameof(ownerUserId));
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var owner = await _userManager.FindByIdAsync(ownerUserId.ToString());
        if (owner is null)
        {
            throw new BusinessConflictException("The organization owner must be an existing user.");
        }

        var ownerRoleIsActive = await _context.OrganizationRoles
            .AnyAsync(role => role.Id == OrganizationRoleType.Owner && role.IsActive, cancellationToken);
        if (!ownerRoleIsActive)
        {
            throw new InvalidOperationException("The system Owner organization role is unavailable.");
        }

        var organization = new Organization(name, document, slug);
        var membership = new OrganizationMember(
            organization.Id, owner.Id, OrganizationRoleType.Owner, DateTime.UtcNow);
        _context.Organizations.Add(organization);
        _context.OrganizationMembers.Add(membership);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return organization;
    }

    public async Task<OrganizationInvitationTicketDTO> CreateInvitationAsync(
        Guid createdByUserId,
        Guid organizationId,
        OrganizationRoleType organizationRoleType,
        string email,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(organizationRoleType))
        {
            throw new ArgumentOutOfRangeException(nameof(organizationRoleType));
        }

        var grantorRoleCode = await _context.OrganizationMembers
            .AsNoTracking()
            .Where(member => member.OrganizationId == organizationId &&
                             member.UserId == createdByUserId &&
                             member.Status == MembershipStatusEnum.Active &&
                             member.Organization.Status == OrganizationStatusEnum.Active &&
                             member.OrganizationRole.IsActive)
            .Select(member => member.OrganizationRole.Code)
            .SingleOrDefaultAsync(cancellationToken);
        if (grantorRoleCode is null)
        {
            throw new BusinessConflictException("An active organization member is required to invite users.");
        }

        var role = await _context.OrganizationRoles
            .SingleOrDefaultAsync(candidate => candidate.Id == organizationRoleType && candidate.IsActive,
                cancellationToken);
        if (role is null || !OrganizationRoleGrantPolicy.CanGrant(grantorRoleCode, role.Code))
        {
            throw new BusinessConflictException("The inviter cannot grant the requested organization role.");
        }

        var plainTextToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var invitation = new OrganizationInvitation(
            organizationId,
            createdByUserId,
            organizationRoleType,
            email,
            plainTextToken,
            expiresAtUtc);
        _context.OrganizationInvitations.Add(invitation);
        await _context.SaveChangesAsync(cancellationToken);
        return new OrganizationInvitationTicketDTO(invitation, plainTextToken);
    }

    public async Task<OrganizationMember> AcceptInvitationAsync(
        string token,
        string? firstName,
        string? lastName,
        string? password,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var tokenHash = OrganizationInvitation.ComputeTokenHash(token);
        var invitation = await _context.OrganizationInvitations
            .SingleOrDefaultAsync(candidate => candidate.TokenHash == tokenHash, cancellationToken);
        var acceptedAtUtc = DateTime.UtcNow;
        if (invitation is null || !invitation.HasValidToken(token, acceptedAtUtc))
        {
            throw new BusinessConflictException("The invitation is invalid, expired, revoked, or already used.");
        }

        var organizationIsActive = await _context.Organizations
            .AnyAsync(organization => organization.Id == invitation.OrganizationId &&
                                      organization.Status == OrganizationStatusEnum.Active,
                cancellationToken);
        if (!organizationIsActive)
        {
            throw new BusinessConflictException("The invitation organization is not active.");
        }

        var requestedRoleIsActive = await _context.OrganizationRoles
            .AnyAsync(role => role.Id == invitation.OrganizationRoleId && role.IsActive, cancellationToken);
        if (!requestedRoleIsActive)
        {
            throw new BusinessConflictException("The invited organization role is no longer active.");
        }

        var user = await _userManager.FindByEmailAsync(invitation.Email);
        var authenticatedUserId = _currentUserContext.UserId;
        var authenticatedEmail = _currentUserContext.Email;
        if (user is not null &&
            (authenticatedUserId != user.Id ||
             !string.Equals(authenticatedEmail?.Trim(), invitation.NormalizedEmail,
                 StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessConflictException(
                "Sign in to the account invited to this organization before accepting the invitation.");
        }

        if (user is null)
        {
            if (authenticatedUserId.HasValue &&
                !string.Equals(authenticatedEmail?.Trim(), invitation.NormalizedEmail,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessConflictException(
                    "The signed-in account does not match the email address on the invitation.");
            }

            if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new BusinessConflictException(
                    "New invited users must provide a first name, last name, and password.");
            }

            user = new ApplicationUser
            {
                UserName = invitation.Email,
                Email = invitation.Email,
                FirstName = firstName.Trim(),
                LastName = lastName.Trim()
            };
            var createResult = await _userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(error =>
                    $"{error.Code}: {error.Description}"));
                throw new BusinessConflictException($"The invited user could not be created. {errors}");
            }
        }

        var existingMember = await _context.OrganizationMembers
            .SingleOrDefaultAsync(member => member.OrganizationId == invitation.OrganizationId &&
                                            member.UserId == user.Id,
                cancellationToken);
        OrganizationMember member;
        if (existingMember is null)
        {
            member = new OrganizationMember(
                invitation.OrganizationId, user.Id, invitation.OrganizationRoleId, acceptedAtUtc);
            _context.OrganizationMembers.Add(member);
        }
        else if (existingMember.Status is MembershipStatusEnum.Removed or MembershipStatusEnum.Pending)
        {
            existingMember.ChangeRole(invitation.OrganizationRoleId);
            existingMember.Activate();
            member = existingMember;
        }
        else
        {
            throw new BusinessConflictException("The user already has an active or suspended membership.");
        }

        invitation.Accept(token, acceptedAtUtc);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessConflictException("The invitation has already been used.");
        }

        return member;
    }
}
