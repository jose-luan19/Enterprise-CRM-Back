using Application.Features.Organizations.AcceptInvitation.Commands;
using Application.Features.Organizations.AcceptInvitation.Validators;

namespace UnitTests.Application.Features.Organizations.AcceptInvitation.Validators;

public sealed class AcceptInvitationCommandValidatorTests
{
    private readonly AcceptInvitationCommandValidator _validator = new();

    [Fact]
    public async Task Validate_WithOnlyToken_IsValid()
    {
        var result = await _validator.ValidateAsync(
            new AcceptInvitationCommand("valid-token", null, null, null), TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validate_WithAllFieldsValid_IsValid()
    {
        var result = await _validator.ValidateAsync(
            new AcceptInvitationCommand("valid-token", "Casey", "Jones", "Strong1!"), TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Validate_RequiresNonEmptyToken(string? token)
    {
        var result = await _validator.ValidateAsync(
            new AcceptInvitationCommand(token!, null, null, null), TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal("Token", error.PropertyName);
        Assert.Equal("Invitation token is required.", error.ErrorMessage);
    }

    [Theory]
    [InlineData("", null, null)]
    [InlineData(" ", null, null)]
    public async Task Validate_WhenFirstNameProvidedButEmpty_IsInvalid(string firstName, string? lastName, string? password)
    {
        var result = await _validator.ValidateAsync(
            new AcceptInvitationCommand("valid-token", firstName, lastName, password), TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == "FirstName" && error.ErrorMessage == "First name cannot be empty.");
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(null, "   ")]
    public async Task Validate_WhenLastNameProvidedButEmpty_IsInvalid(string? firstName, string lastName)
    {
        var result = await _validator.ValidateAsync(
            new AcceptInvitationCommand("valid-token", firstName, lastName, null), TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, error =>
            error.PropertyName == "LastName" && error.ErrorMessage == "Last name cannot be empty.");
    }

    [Theory]
    [InlineData("", "Password cannot be empty.")]
    [InlineData("Ab1!", "Password must contain at least 6 characters.")]
    [InlineData("abcdef1!", "Password must contain at least one uppercase letter.")]
    [InlineData("ABCDEF1!", "Password must contain at least one lowercase letter.")]
    [InlineData("Abcdefg!", "Password must contain at least one digit.")]
    [InlineData("Abcdefg1", "Password must contain at least one special character.")]
    public async Task Validate_ReportsPasswordRuleViolations(string password, string expectedMessage)
    {
        var result = await _validator.ValidateAsync(
            new AcceptInvitationCommand("valid-token", null, null, password), TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
        var passwordError = Assert.Single(result.Errors, error => error.PropertyName == "Password");
        Assert.Equal(expectedMessage, passwordError.ErrorMessage);
    }
}
