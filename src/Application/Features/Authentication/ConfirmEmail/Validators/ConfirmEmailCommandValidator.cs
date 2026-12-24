using Application.Features.Authentication.ConfirmEmail.Commands;
using FluentValidation;

namespace Application.Features.Authentication.ConfirmEmail.Validators;

public sealed class ConfirmEmailCommandValidator : AbstractValidator<ConfirmEmailCommand>
{
    public ConfirmEmailCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Token)
            .NotEmpty();
    }
}
