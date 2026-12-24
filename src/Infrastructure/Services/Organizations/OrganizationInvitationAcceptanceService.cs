using System.Data;
using Application.Exceptions;
using Application.Interfaces.Authentication;
using Application.Interfaces.Context;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Application.Models.Organizations;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Services.Organizations;

public sealed class OrganizationInvitationAcceptanceService(
    IBaseRepository<OrganizationInvitation> invitationRepository,
    IBaseRepository<OrganizationMember> membershipRepository,
    IBaseRepository<OrganizationRole> organizationRoleRepository,
    IBaseRepository<Organization> organizationRepository,
    UserManager<ApplicationUser> userManager,
    ICurrentUserContext currentUser,
    IUnitOfWork unitOfWork,
    IEmailConfirmationService emailConfirmationService)
    : IOrganizationInvitationAcceptanceService
{
    public async Task<InvitationAcceptanceResult> AcceptAsync(
        InvitationAcceptanceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Token);

        await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var transactionCommitted = false;

        try
        {
            var now = DateTime.UtcNow;
            var tokenHash = OrganizationInvitation.ComputeTokenHash(request.Token);

            var invitation = await invitationRepository.GetByFieldAsync(
                x => x.TokenHash == tokenHash,
                cancellationToken);

            if (invitation is null ||
                !invitation.HasValidToken(request.Token, now))
            {
                throw new BusinessConflictException(
                    "invitation_unavailable",
                    "The invitation is invalid, expired or no longer available.");
            }

            var organization = await organizationRepository.GetByIdAsync(
                invitation.OrganizationId,
                organization => organization.Id,
                cancellationToken);

            if (organization is null ||
                organization.Status != OrganizationStatusEnum.Active)
            {
                throw new BusinessConflictException(
                    "organization_inactive",
                    "The organization is not active.");
            }

            var organizationRole = await organizationRoleRepository.GetByIdAsync(
                invitation.OrganizationRoleId,
                role => role.Id,
                cancellationToken);

            if (organizationRole is null || !organizationRole.IsActive)
            {
                throw new BusinessConflictException(
                    "organization_role_inactive",
                    "The invitation role is no longer active.");
            }

            var existingUser = await userManager.FindByEmailAsync(
                invitation.Email);

            Guid userId;
            var userCreated = false;

            if (currentUser.UserId.HasValue)
            {
                var authenticatedEmail = userManager.NormalizeEmail(
                    currentUser.Email?.Trim());

                if (existingUser is null ||
                    existingUser.Id != currentUser.UserId.Value ||
                    existingUser.NormalizedEmail != invitation.NormalizedEmail ||
                    authenticatedEmail != invitation.NormalizedEmail)
                {
                    throw new BusinessConflictException(
                        "invitation_email_mismatch",
                        "The authenticated account does not match the invitation.");
                }

                userId = existingUser.Id;
            }
            else
            {
                if (existingUser is not null)
                {
                    throw new BusinessConflictException(
                        "invitation_account_exists",
                        "An account already exists for this invitation. Sign in to accept it.");
                }

                var newUser = new ApplicationUser
                {
                    UserName = invitation.Email,
                    Email = invitation.Email,
                    FirstName = request.FirstName!.Trim(),
                    LastName = request.LastName!.Trim(),
                    EmailConfirmed = false
                };

                var identityResult = await userManager.CreateAsync(
                    newUser,
                    request.Password!);

                if (!identityResult.Succeeded)
                {
                    throw new IdentityOperationException(
                        identityResult.Errors.Select(error => error.Description));
                }

                userId = newUser.Id;
                userCreated = true;
            }

            var membership = await membershipRepository.GetByFieldAsync(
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

                await membershipRepository.AddAsync(
                    membership,
                    cancellationToken);
            }
            else
            {
                if (membership.Status is not (
                    MembershipStatusEnum.Pending or
                    MembershipStatusEnum.Removed))
                {
                    throw new BusinessConflictException(
                        "membership_already_exists",
                        "The user already has an active, suspended or unavailable membership.");
                }

                membership.ChangeRole(invitation.OrganizationRoleId);
                membership.Activate();
            }

            invitation.Accept(request.Token, now);

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await unitOfWork.CommitTransactionAsync(cancellationToken);
            transactionCommitted = true;
            if (userCreated)
                await emailConfirmationService.SendConfirmationAsync(userId, cancellationToken);


            return new InvitationAcceptanceResult(
                userId,
                invitation.OrganizationId,
                userCreated);
        }
        catch
        {
            if (!transactionCommitted)
                await unitOfWork.RollbackTransactionAsync(CancellationToken.None);

            throw;
        }
    }
}
