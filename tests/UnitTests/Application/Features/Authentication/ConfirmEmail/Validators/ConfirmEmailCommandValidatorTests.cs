using Application.Features.Authentication.ConfirmEmail.Commands;
using Application.Features.Authentication.ConfirmEmail.Validators;

namespace UnitTests.Application.Features.Authentication.ConfirmEmail.Validators;

public sealed class ConfirmEmailCommandValidatorTests
{
    [Fact]
    public async Task Validate_WhenUserAndTokenAreValid_IsValid()
    {
        var result = await new ConfirmEmailCommandValidator().ValidateAsync(
            new ConfirmEmailCommand(Guid.NewGuid(), "token"), TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_RequiresUserAndToken()
    {
        var result = await new ConfirmEmailCommandValidator().ValidateAsync(
            new ConfirmEmailCommand(Guid.Empty, ""), TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == "UserId");
        Assert.Contains(result.Errors, error => error.PropertyName == "Token");
    }
}
