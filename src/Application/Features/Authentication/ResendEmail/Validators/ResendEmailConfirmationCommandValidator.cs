using Application.Features.Authentication.ResendEmail.Commands;
using FluentValidation;

namespace Application.Features.Authentication.ResendEmail.Validators;

public sealed class ResendEmailConfirmationCommandValidator : AbstractValidator<ResendEmailConfirmationCommand>
{
    public ResendEmailConfirmationCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress();
    }
}
