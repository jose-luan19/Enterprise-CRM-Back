using Application.Features.Authentication.ResendEmail.Commands;
using Application.Features.Authentication.ResendEmail.Validators;

namespace UnitTests.Application.Features.Authentication.ResendEmail.Validators;

public sealed class ResendEmailConfirmationCommandValidatorTests
{
    [Fact]
    public async Task Validate_AcceptsValidEmail()
    {
        var result = await new ResendEmailConfirmationCommandValidator()
            .ValidateAsync(new ResendEmailConfirmationCommand("person@example.test"), TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task Validate_RequiresValidEmail(string email)
    {
        var result = await new ResendEmailConfirmationCommandValidator()
            .ValidateAsync(new ResendEmailConfirmationCommand(email), TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == "Email");
    }
}
