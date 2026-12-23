using Application.Interfaces.Context;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication.External.Interfaces;
using Infrastructure.Identity.Services.Authentication.External.Models;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Identity.Services.Authentication.External;

public sealed class ExternalRegistrationService(

    UserManager<ApplicationUser> userManager,
    IExternalUserProvisioningService userProvisioningService,
    IRegistrationCompletionService registrationCompletionService,
    IUnitOfWork unitOfWork,
    ICurrentActorService currentActorService) : IExternalRegistrationService
{
    public async Task<ExternalRegistrationResult> RegisterAsync(
       ExternalRegistrationRequest request,
       CancellationToken cancellationToken = default)
    {
        await unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        try
        {
            Guid userId;
            var userCreated = false;

            if (request.ExistingUserId.HasValue)
            {
                var existingUser = await userManager.FindByLoginAsync(
                    request.Provider,
                    request.ProviderKey);

                if (existingUser is null ||
                    existingUser.Id != request.ExistingUserId.Value)
                {
                    throw new InvalidOperationException(
                        "The external login does not belong to the specified user.");
                }

                userId = existingUser.Id;
            }
            else
            {
                userId = await userProvisioningService.ProvisionAsync(
                    new ExternalUserProvisioningRequest(
                        request.Provider,
                        request.ProviderKey,
                        request.Email,
                        request.FirstName,
                        request.LastName),
                    cancellationToken);

                userCreated = true;
            }

            using (currentActorService.UseUserActor(userId))
            {
                await registrationCompletionService.CompleteAsync(
                    userId,
                    request.OrganizationName,
                    request.Document,
                    cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            await unitOfWork.CommitTransactionAsync(cancellationToken);

            return new ExternalRegistrationResult(
                userId,
                userCreated);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(
                CancellationToken.None);

            throw;
        }
    }
}
