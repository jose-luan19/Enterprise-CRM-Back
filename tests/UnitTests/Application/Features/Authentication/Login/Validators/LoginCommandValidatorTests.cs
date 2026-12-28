using Application.Features.Authentication.Login.Commands;
using Application.Features.Authentication.Login.Validators;

namespace UnitTests.Application.Features.Authentication.Login.Validators;

public sealed class LoginCommandValidatorTests
{
    [Fact]
    public async Task Validate_AcceptsValidCredentials()
    {
        var result = await new LoginCommandValidator().ValidateAsync(
            new LoginCommand("person@example.test", "Strong1!"), TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("", "Strong1!", "Email")]
    [InlineData("not-an-email", "Strong1!", "Email")]
    [InlineData("person@example.test", "", "Password")]
    [InlineData("person@example.test", "weak", "Password")]
    [InlineData("person@example.test", "weakpass", "Password")]
    [InlineData("person@example.test", "WEAKPASS1!", "Password")]
    [InlineData("person@example.test", "StrongPass", "Password")]
    [InlineData("person@example.test", "StrongPass1", "Password")]
    public async Task Validate_ReportsInvalidFields(string email, string password, string field)
    {
        var result = await new LoginCommandValidator().ValidateAsync(
            new LoginCommand(email, password), TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, error => error.PropertyName == field);
    }

    [Fact]
    public async Task Validate_StopsEmailRulesAfterEmptyEmail()
    {
        var result = await new LoginCommandValidator().ValidateAsync(
            new LoginCommand("", "Strong1!"), TestContext.Current.CancellationToken);

        var emailErrors = Assert.Single(result.Errors, error => error.PropertyName == "Email");
        Assert.Equal("Email is required.", emailErrors.ErrorMessage);
    }
}
