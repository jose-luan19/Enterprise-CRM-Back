
using Application.Interfaces.Authentication;
using Application.Interfaces.Context;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using FluentValidation;
using MediatR;
using TaskThread = System.Threading.Tasks.Task;

namespace Application.Features.Authentication.Register.Commands;

public sealed class RegisterCommandHandler(
    IUserRegistrationService userRegistrationService,
    IRegistrationCompletionService registrationCompletionService,
    IUnitOfWork unitOfWork,
    IEmailConfirmationService emailConfirmationService,
    ICurrentActorService currentActorService) : IRequestHandler<RegisterCommand>
{
    public async TaskThread Handle(
        RegisterCommand request,
        CancellationToken cancellationToken)
    {
        await unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);
        var transactionCommitted = false;
        try
        {
            var userResult = await userRegistrationService.CreateUserAsync(
                request.FirstName,
                request.LastName,
                request.Email,
                request.Password);

            if (!userResult.Succeeded)
            {
                throw new ValidationException(
                    userResult.Errors.Select(error =>
                        new FluentValidation.Results.ValidationFailure(
                            "Identity",
                            error)));
            }

            if (userResult.UserId is not Guid userId)
            {
                throw new InvalidOperationException(
                    "User registration succeeded but no user ID was returned.");
            }

            using (currentActorService.UseUserActor(userId))
            {
                await registrationCompletionService.CompleteAsync(userId, request.OrganizationName, request.Document, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            await unitOfWork.CommitTransactionAsync(cancellationToken);
            transactionCommitted = true;

            await emailConfirmationService.SendConfirmationAsync(userId, cancellationToken);
        }
        catch
        {
            if (!transactionCommitted)
                await unitOfWork.RollbackTransactionAsync(CancellationToken.None);

            throw;
        }
    }
}
