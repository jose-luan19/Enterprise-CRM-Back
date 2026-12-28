using Application.Features.Authentication.Register;
using Application.Features.Authentication.Register.Commands;

namespace UnitTests.Application.Features.Authentication.Register.Validators;

public sealed class RegisterCommandValidatorTests
{
    [Fact]
    public async Task Validate_AcceptsAllRequiredRegistrationFields()
    {
        var command = new RegisterCommand(
            "First", "Last", "person@example.test", "Strong1!", "Example Org", "ORG-123");

        var result = await new RegisterCommandValidator().ValidateAsync(command, TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("", "Last", "person@example.test", "Strong1!", "Org", "DOC", "FirstName")]
    [InlineData("First", "", "person@example.test", "Strong1!", "Org", "DOC", "LastName")]
    [InlineData("First", "Last", "bad", "Strong1!", "Org", "DOC", "Email")]
    [InlineData("First", "Last", "person@example.test", "", "Org", "DOC", "Password")]
    [InlineData("First", "Last", "person@example.test", "Strong1!", "", "DOC", "OrganizationName")]
    [InlineData("First", "Last", "person@example.test", "Strong1!", "Org", "", "Document")]
    public async Task Validate_ReportsMissingOrInvalidFields(
        string firstName, string lastName, string email, string password,
        string organizationName, string document, string field)
    {
        var command = new RegisterCommand(firstName, lastName, email, password, organizationName, document);

        var result = await new RegisterCommandValidator().ValidateAsync(command, TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, error => error.PropertyName == field);
    }
}
