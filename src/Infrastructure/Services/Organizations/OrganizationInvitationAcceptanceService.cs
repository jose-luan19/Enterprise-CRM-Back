using System.Data;
using Application.Interfaces.Context;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Application.Models.Organizations;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services.Organizations;

public sealed class OrganizationInvitationAcceptanceService(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    ICurrentUserContext currentUser,
    IUnitOfWork unitOfWork)
    : IOrganizationInvitationAcceptanceService
{
    public async Task<InvitationAcceptanceResult> AcceptAsync(
        InvitationAcceptanceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Token);

        await unitOfWork.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var now = DateTime.UtcNow;
            var tokenHash = OrganizationInvitation.ComputeTokenHash(request.Token);

            var invitation = await dbContext.OrganizationInvitations
                .Include(x => x.Organization)
                .Include(x => x.OrganizationRole)
                .FirstOrDefaultAsync(
                    x => x.TokenHash == tokenHash,
                    cancellationToken);

            if (invitation is null ||
                !invitation.HasValidToken(request.Token, now))
            {
                throw new InvalidOperationException(
                    "The invitation is invalid, expired or no longer available.");
            }

            if (invitation.Organization.Status != OrganizationStatusEnum.Active)
            {
                throw new InvalidOperationException(
                    "The organization is not active.");
            }

            if (!invitation.OrganizationRole.IsActive)
            {
                throw new InvalidOperationException(
                    "The invitation role is no longer active.");
            }

            var normalizedEmail = invitation.NormalizedEmail;
            var existingUser = await userManager.FindByEmailAsync(invitation.Email);

            Guid userId;
            var userCreated = false;

            if (currentUser.UserId.HasValue)
            {
                if (existingUser is null ||
                    existingUser.Id != currentUser.UserId.Value ||
                    existingUser.NormalizedEmail != normalizedEmail ||
                    !string.Equals(
                        currentUser.Email?.Trim(),
                        invitation.Email,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "The authenticated account does not match the invitation.");
                }

                userId = existingUser.Id;
            }
            else
            {
                if (existingUser is not null)
                {
                    throw new InvalidOperationException(
                        "An account already exists for this invitation. Sign in to accept it.");
                }

                if (string.IsNullOrWhiteSpace(request.FirstName) ||
                    string.IsNullOrWhiteSpace(request.LastName) ||
                    string.IsNullOrWhiteSpace(request.Password))
                {
                    throw new InvalidOperationException(
                        "First name, last name and password are required.");
                }

                var newUser = new ApplicationUser
                {
                    UserName = invitation.Email,
                    Email = invitation.Email,
                    FirstName = request.FirstName.Trim(),
                    LastName = request.LastName.Trim(),
                    EmailConfirmed = false
                };

                var identityResult = await userManager.CreateAsync(
                    newUser,
                    request.Password);

                if (!identityResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        string.Join("; ", identityResult.Errors.Select(x => x.Description)));
                }

                userId = newUser.Id;
                userCreated = true;
            }

            var membership = await dbContext.OrganizationMembers
                .FirstOrDefaultAsync(
                    x => x.OrganizationId == invitation.OrganizationId &&
                         x.UserId == userId,
                    cancellationToken);

            if (membership is null)
            {
                membership = new OrganizationMember(
                    invitation.OrganizationId,
                    userId,
                    invitation.OrganizationRoleId,
                    now);

                await dbContext.OrganizationMembers.AddAsync(
                    membership,
                    cancellationToken);
            }
            else
            {
                if (membership.Status is MembershipStatusEnum.Active
                    or MembershipStatusEnum.Suspended)
                {
                    throw new InvalidOperationException(
                        "The user already has an active or suspended membership.");
                }

                membership.ChangeRole(invitation.OrganizationRoleId);
                membership.Activate();
            }

            invitation.Accept(request.Token, now);

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);

            return new InvitationAcceptanceResult(
                userId,
                invitation.OrganizationId,
                userCreated);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
