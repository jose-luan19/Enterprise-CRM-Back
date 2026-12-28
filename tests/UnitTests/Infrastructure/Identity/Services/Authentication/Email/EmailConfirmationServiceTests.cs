using System.Text;
using System.Text.Json;
using Application.Exceptions;
using Application.Interfaces.Email;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication.Email;
using Infrastructure.Options.Email;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Infrastructure.Identity.Services.Authentication.Email;

public sealed class EmailConfirmationServiceTests
{
    [Fact]
    public async Task SendConfirmation_SendsEncodedConfirmationLink()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Person", LastName = "Test", Email = "person@example.test" };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetEmailAsync(user)).ReturnsAsync(user.Email);
        users.Setup(x => x.GenerateEmailConfirmationTokenAsync(user)).ReturnsAsync("test-token+/=");
        var mail = new Mock<IEmailSender>();
        var service = CreateService(users.Object, mail.Object);

        await service.SendConfirmationAsync(user.Id, TestContext.Current.CancellationToken);

        mail.Verify(x => x.SendAsync(
            "person@example.test",
            "[Enterprise CRM] Confirm your email address",
            It.Is<string>(body => body.Contains("confirm.example.test/confirm?userId=" + user.Id) &&
                                  body.Contains("token=") && body.Contains("Confirm email address")),
            TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task SendConfirmation_ThrowsNotFoundWhenUserDoesNotExist()
    {
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);
        var service = CreateService(users.Object, Mock.Of<IEmailSender>());

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.SendConfirmationAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));

        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task SendConfirmation_DoesNothingWhenEmailIsAlreadyConfirmed()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Person", LastName = "Test", EmailConfirmed = true };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        var mail = new Mock<IEmailSender>();
        var service = CreateService(users.Object, mail.Object);

        await service.SendConfirmationAsync(user.Id, TestContext.Current.CancellationToken);

        mail.VerifyNoOtherCalls();
        users.Verify(x => x.GetEmailAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Theory]
    [InlineData("Microsoft")]
    [InlineData("")]
    public async Task SendExternalAccountLinkConfirmation_RejectsUnsupportedProvider(string provider)
    {
        var users = CreateUserManager();
        var service = CreateService(users.Object, Mock.Of<IEmailSender>());

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.SendExternalAccountLinkConfirmationAsync(
                Guid.NewGuid(), provider, "provider-key", "person@example.test",
                TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
        users.Verify(x => x.FindByIdAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task SendExternalAccountLinkConfirmation_RejectsMissingProviderData()
    {
        var service = CreateService(CreateUserManager().Object, Mock.Of<IEmailSender>());

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.SendExternalAccountLinkConfirmationAsync(
                Guid.NewGuid(), "Google", " ", "person@example.test",
                TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task SendExternalAccountLinkConfirmation_RejectsEmailMismatch()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Person", LastName = "Test", Email = "local@example.test" };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetEmailAsync(user)).ReturnsAsync(user.Email);
        var mail = new Mock<IEmailSender>();
        var service = CreateService(users.Object, mail.Object);

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.SendExternalAccountLinkConfirmationAsync(
                user.Id, "Google", "google-key", "different@example.test",
                TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
        mail.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ResendConfirmation_DoesNothingForUnknownOrConfirmedAccount()
    {
        var users = CreateUserManager();
        users.Setup(x => x.FindByEmailAsync("unknown@example.test"))
            .ReturnsAsync((ApplicationUser?)null);
        var confirmed = new ApplicationUser { FirstName = "Person", LastName = "Test", EmailConfirmed = true };
        users.Setup(x => x.FindByEmailAsync("confirmed@example.test")).ReturnsAsync(confirmed);
        var mail = new Mock<IEmailSender>();
        var service = CreateService(users.Object, mail.Object);

        await service.ResendConfirmationAsync("unknown@example.test", TestContext.Current.CancellationToken);
        await service.ResendConfirmationAsync("confirmed@example.test", TestContext.Current.CancellationToken);

        mail.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ConfirmAsync_DecodesAndConfirmsEmailToken()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Person", LastName = "Test", Email = "person@example.test" };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.ConfirmEmailAsync(user, "confirmation-token"))
            .ReturnsAsync(IdentityResult.Success);
        var service = CreateService(users.Object, Mock.Of<IEmailSender>());
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes("confirmation-token"));

        await service.ConfirmAsync(user.Id, encodedToken, null, TestContext.Current.CancellationToken);

        users.Verify(x => x.ConfirmEmailAsync(user, "confirmation-token"), Times.Once);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsWhenIdentityRejectsConfirmationToken()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Person", LastName = "Test", Email = "person@example.test" };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.ConfirmEmailAsync(user, "bad-token"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "invalid" }));
        var service = CreateService(users.Object, Mock.Of<IEmailSender>());
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes("bad-token"));

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, encodedToken, null, TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task ConfirmAsync_SkipsIdentityConfirmationWhenEmailIsAlreadyConfirmed()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Person", LastName = "Test", Email = "person@example.test", EmailConfirmed = true };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        var service = CreateService(users.Object, Mock.Of<IEmailSender>());

        await service.ConfirmAsync(user.Id, "unused-token", null, TestContext.Current.CancellationToken);

        users.Verify(x => x.ConfirmEmailAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("Google", null, "person@example.test")]
    [InlineData("GitHub", "", "person@example.test")]
    [InlineData("Google", " ", "person@example.test")]
    [InlineData("GitHub", "key", null)]
    [InlineData("Google", "key", "")]
    [InlineData("GitHub", "key", " ")]
    public async Task SendExternalAccountLinkConfirmation_RejectsBlankKeyOrEmail(
        string provider,
        string? providerKey,
        string? email)
    {
        var service = CreateService(CreateUserManager().Object, Mock.Of<IEmailSender>());

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.SendExternalAccountLinkConfirmationAsync(
                Guid.NewGuid(), provider, providerKey!, email!,
                TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
    }

    [Theory]
    [InlineData("Google")]
    [InlineData("GitHub")]
    public async Task SendExternalAccountLinkConfirmation_SendsProtectedExternalLinkEmail(
        string provider)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Person",
            LastName = "Test",
            Email = "person@example.test"
        };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetEmailAsync(user)).ReturnsAsync("PERSON@EXAMPLE.TEST");
        users.Setup(x => x.GenerateEmailConfirmationTokenAsync(user)).ReturnsAsync("raw-token+/=");
        var bodies = new List<string>();
        var subjects = new List<string>();
        var mail = CreateMailCapture(bodies, subjects);
        var service = CreateService(users.Object, mail.Object);

        await service.SendExternalAccountLinkConfirmationAsync(
            user.Id, provider, "provider-key-123", user.Email, TestContext.Current.CancellationToken);

        mail.Verify(x => x.SendAsync(
            "PERSON@EXAMPLE.TEST",
            It.IsAny<string>(),
            It.IsAny<string>(),
            TestContext.Current.CancellationToken), Times.Once);
        Assert.Equal($"[{ApplicationName}] Confirm your email to link {provider}", Assert.Single(subjects));
        Assert.Contains(provider, Assert.Single(bodies));
        var query = ExtractQueryParameters(bodies[0]);
        Assert.Equal(user.Id.ToString(), query["userId"].ToString());
        Assert.Equal("raw-token+/=", Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(query["token"].ToString())));
        Assert.False(string.IsNullOrWhiteSpace(query["externalLinkToken"].ToString()));
    }

    [Fact]
    public async Task SendConfirmation_ThrowsWhenUserEmailIsMissing()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Person", LastName = "Test" };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetEmailAsync(user)).ReturnsAsync((string?)null);
        var service = CreateService(users.Object, Mock.Of<IEmailSender>());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SendConfirmationAsync(user.Id, TestContext.Current.CancellationToken));

        Assert.Equal("User email not found.", exception.Message);
    }

    [Fact]
    public async Task SendConfirmation_ThrowsWhenConfirmationUrlIsNotConfigured()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Person",
            LastName = "Test",
            Email = "person@example.test"
        };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetEmailAsync(user)).ReturnsAsync(user.Email);
        users.Setup(x => x.GenerateEmailConfirmationTokenAsync(user)).ReturnsAsync("token");
        var mail = new Mock<IEmailSender>();
        var service = CreateService(users.Object, mail.Object, CreateConfiguration(confirmationUrl: null));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SendConfirmationAsync(user.Id, TestContext.Current.CancellationToken));

        Assert.Equal("Email confirmation URL is not configured.", exception.Message);
        mail.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ResendConfirmation_SendsEmailForExistingUnconfirmedUser()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Person",
            LastName = "Test",
            Email = "person@example.test"
        };
        var users = CreateUserManager();
        users.Setup(x => x.FindByEmailAsync(user.Email)).ReturnsAsync(user);
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetEmailAsync(user)).ReturnsAsync(user.Email);
        users.Setup(x => x.GenerateEmailConfirmationTokenAsync(user)).ReturnsAsync("token");
        var mail = new Mock<IEmailSender>();
        var service = CreateService(users.Object, mail.Object);

        await service.ResendConfirmationAsync(user.Email, TestContext.Current.CancellationToken);

        mail.Verify(x => x.SendAsync(
            user.Email,
            It.IsAny<string>(),
            It.IsAny<string>(),
            TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsWhenUserDoesNotExist()
    {
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);
        var service = CreateService(users.Object, Mock.Of<IEmailSender>());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ConfirmAsync(Guid.NewGuid(), "token", null, TestContext.Current.CancellationToken));

        Assert.Equal("User not found.", exception.Message);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsBadRequestForMalformedConfirmationToken()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Person",
            LastName = "Test",
            Email = "person@example.test"
        };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        var service = CreateService(users.Object, Mock.Of<IEmailSender>());

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "not-valid-base64!", null, TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
        users.Verify(x => x.ConfirmEmailAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsBadRequestWhenExternalLinkTokenIsNotBase64()
    {
        var (service, users, _, user) = CreateConfirmedUserWithLinkMocks();

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", "%%%not-base64%%%", TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("The external account confirmation link is invalid or expired.", exception.Message);
        users.Verify(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsBadRequestWhenExternalLinkTokenCannotBeUnprotected()
    {
        var (service, _, _, user) = CreateConfirmedUserWithLinkMocks();
        var garbageBytesToken = Convert.ToBase64String(
            Enumerable.Range(1, 64).Select(i => (byte)(i * 7)).ToArray());

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", garbageBytesToken, TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsBadRequestWhenExternalLinkPayloadDeserializesToNull()
    {
        var (service, _, _, user) = CreateConfirmedUserWithLinkMocks();
        var token = ProtectPayload("null");

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", token, TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsBadRequestWhenExternalLinkPayloadIsMalformedJson()
    {
        var (service, _, _, user) = CreateConfirmedUserWithLinkMocks();
        var token = ProtectPayload("{ not-valid-json ");

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", token, TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsBadRequestWhenProtectorFailsWithNonCryptographicError()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Person",
            LastName = "Test",
            Email = "person@example.test",
            EmailConfirmed = true
        };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        var protector = new Mock<IDataProtector>();
        protector.Setup(x => x.CreateProtector(It.IsAny<string>())).Returns(protector.Object);
        protector.Setup(x => x.Protect(It.IsAny<byte[]>())).Returns((byte[] input) => input);
        var provider = new Mock<IDataProtectionProvider>();
        provider.Setup(x => x.CreateProtector("EnterpriseCRM.ExternalAccountLink.v1"))
            .Returns(protector.Object);
        var validEnvelopeToken = provider.Object
            .CreateProtector("EnterpriseCRM.ExternalAccountLink.v1")
            .ToTimeLimitedDataProtector()
            .Protect("{}", TimeSpan.FromHours(1));
        protector.Setup(x => x.Unprotect(It.IsAny<byte[]>()))
            .Throws(new InvalidOperationException("Inner protector failure."));
        var service = CreateService(
            users.Object, Mock.Of<IEmailSender>(), dataProtectionProvider: provider.Object);

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", validEnvelopeToken, TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
    }

    [Theory]
    [InlineData("other_user")]
    [InlineData("unsupported_provider")]
    [InlineData("email_mismatch")]
    public async Task ConfirmAsync_RejectsExternalLinkWithMismatchedClaims(string mismatchKind)
    {
        var (service, users, signIn, user) = CreateConfirmedUserWithLinkMocks();
        var linkUserId = mismatchKind == "other_user" ? Guid.NewGuid() : user.Id;
        var provider = mismatchKind == "unsupported_provider" ? "Microsoft" : "GitHub";
        var email = mismatchKind == "email_mismatch" ? "other@example.test" : user.Email!;
        var token = ProtectExternalLink(linkUserId, email, provider, "google-key");

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", token, TestContext.Current.CancellationToken));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("The external account confirmation link is invalid.", exception.Message);
        users.Verify(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()), Times.Never);
        signIn.Verify(x => x.SignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_ConfirmsEmailLinksExternalAccountAndSignsIn()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Person",
            LastName = "Test",
            Email = "person@example.test"
        };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        users.Setup(x => x.GetEmailAsync(user)).ReturnsAsync(user.Email);
        users.Setup(x => x.GenerateEmailConfirmationTokenAsync(user)).ReturnsAsync("raw-confirm-token");
        users.Setup(x => x.ConfirmEmailAsync(user, "raw-confirm-token")).ReturnsAsync(IdentityResult.Success);
        users.Setup(x => x.IsLockedOutAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.GetTwoFactorEnabledAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.FindByLoginAsync("Google", "google-key")).ReturnsAsync((ApplicationUser?)null);
        users.Setup(x => x.AddLoginAsync(user, It.IsAny<UserLoginInfo>())).ReturnsAsync(IdentityResult.Success);
        var signIn = CreateSignInManager(users.Object);
        var bodies = new List<string>();
        var mail = CreateMailCapture(bodies);
        var service = CreateService(users.Object, mail.Object, signInManager: signIn.Object);

        await service.SendExternalAccountLinkConfirmationAsync(
            user.Id, "Google", "google-key", user.Email, TestContext.Current.CancellationToken);
        var query = ExtractQueryParameters(Assert.Single(bodies));

        await service.ConfirmAsync(
            user.Id,
            query["token"].ToString(),
            query["externalLinkToken"].ToString(),
            TestContext.Current.CancellationToken);

        users.Verify(x => x.ConfirmEmailAsync(user, "raw-confirm-token"), Times.Once);
        users.Verify(x => x.AddLoginAsync(
            user,
            It.Is<UserLoginInfo>(l => l.LoginProvider == "Google" && l.ProviderKey == "google-key")), Times.Once);
        signIn.Verify(x => x.SignInAsync(user, false, "Google"), Times.Once);
    }

    [Fact]
    public async Task ConfirmAsync_LinksWhenExternalLoginAlreadyBelongsToSameUser()
    {
        var (service, users, signIn, user) = CreateConfirmedUserWithLinkMocks();
        var token = ProtectExternalLink(user.Id, user.Email!, "GitHub", "github-key");
        users.Setup(x => x.IsLockedOutAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.GetTwoFactorEnabledAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.FindByLoginAsync("GitHub", "github-key")).ReturnsAsync(user);

        await service.ConfirmAsync(user.Id, "unused", token, TestContext.Current.CancellationToken);

        users.Verify(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()), Times.Never);
        signIn.Verify(x => x.SignInAsync(user, false, "GitHub"), Times.Once);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsForbiddenWhenAccountIsLockedOut()
    {
        var (service, users, signIn, user) = CreateConfirmedUserWithLinkMocks();
        var token = ProtectExternalLink(user.Id, user.Email!, "Google", "google-key");
        users.Setup(x => x.IsLockedOutAsync(user)).ReturnsAsync(true);

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", token, TestContext.Current.CancellationToken));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal("The account is locked and cannot be signed in right now.", exception.Message);
        signIn.Verify(x => x.SignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsForbiddenWhenTwoFactorIsEnabled()
    {
        var (service, users, signIn, user) = CreateConfirmedUserWithLinkMocks();
        var token = ProtectExternalLink(user.Id, user.Email!, "Google", "google-key");
        users.Setup(x => x.IsLockedOutAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.GetTwoFactorEnabledAsync(user)).ReturnsAsync(true);

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", token, TestContext.Current.CancellationToken));

        Assert.Equal(403, exception.StatusCode);
        signIn.Verify(x => x.SignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsConflictWhenExternalLoginBelongsToAnotherUser()
    {
        var (service, users, signIn, user) = CreateConfirmedUserWithLinkMocks();
        var token = ProtectExternalLink(user.Id, user.Email!, "Google", "google-key");
        users.Setup(x => x.IsLockedOutAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.GetTwoFactorEnabledAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.FindByLoginAsync("Google", "google-key"))
            .ReturnsAsync(new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Other", LastName = "User" });

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", token, TestContext.Current.CancellationToken));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("This external account is already linked to another user.", exception.Message);
        users.Verify(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()), Times.Never);
        signIn.Verify(x => x.SignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmAsync_ThrowsConflictWhenAddLoginFails()
    {
        var (service, users, signIn, user) = CreateConfirmedUserWithLinkMocks();
        var token = ProtectExternalLink(user.Id, user.Email!, "Google", "google-key");
        users.Setup(x => x.IsLockedOutAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.GetTwoFactorEnabledAsync(user)).ReturnsAsync(false);
        users.Setup(x => x.FindByLoginAsync("Google", "google-key")).ReturnsAsync((ApplicationUser?)null);
        users.Setup(x => x.AddLoginAsync(user, It.IsAny<UserLoginInfo>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "link failed" }));

        var exception = await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            service.ConfirmAsync(user.Id, "unused", token, TestContext.Current.CancellationToken));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("The external account could not be linked. Try signing in with the provider again.", exception.Message);
        signIn.Verify(x => x.SignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
    }

    private const string ApplicationName = "Enterprise CRM";
    private static readonly IDataProtectionProvider SharedDataProtectionProvider =
        DataProtectionProvider.Create("EnterpriseCRM.UnitTests");

    private static (EmailConfirmationService Service, Mock<UserManager<ApplicationUser>> Users,
        Mock<SignInManager<ApplicationUser>> SignIn, ApplicationUser User) CreateConfirmedUserWithLinkMocks()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Person",
            LastName = "Test",
            Email = "person@example.test",
            EmailConfirmed = true
        };
        var users = CreateUserManager();
        users.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        var signIn = CreateSignInManager(users.Object);
        var service = CreateService(users.Object, Mock.Of<IEmailSender>(), signInManager: signIn.Object);
        return (service, users, signIn, user);
    }

    private static string ProtectExternalLink(Guid userId, string email, string provider, string providerKey)
    {
        var payload = JsonSerializer.Serialize(new
        {
            UserId = userId,
            Email = email,
            Provider = provider,
            ProviderKey = providerKey
        });
        return ProtectPayload(payload);
    }

    private static string ProtectPayload(string payload) =>
        SharedDataProtectionProvider
            .CreateProtector("EnterpriseCRM.ExternalAccountLink.v1")
            .ToTimeLimitedDataProtector()
            .Protect(payload, TimeSpan.FromHours(24));

    private static Dictionary<string, Microsoft.Extensions.Primitives.StringValues> ExtractQueryParameters(
        string htmlBody)
    {
        var decoded = System.Net.WebUtility.HtmlDecode(htmlBody);
        const string marker = "href=\"";
        var start = decoded.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        var end = decoded.IndexOf('"', start);
        var url = new Uri(decoded[start..end]);
        return QueryHelpers.ParseQuery(url.Query);
    }

    private static Mock<IEmailSender> CreateMailCapture(List<string> bodies, List<string>? subjects = null)
    {
        var mail = new Mock<IEmailSender>();
        mail.Setup(x => x.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, string, CancellationToken>((_, subject, body, _) =>
            {
                bodies.Add(body);
                subjects?.Add(subject);
            })
            .Returns(Task.CompletedTask);
        return mail;
    }

    private static IConfiguration CreateConfiguration(string? confirmationUrl = "https://confirm.example.test/confirm")
    {
        var values = new Dictionary<string, string?>();
        if (confirmationUrl is not null)
        {
            values["Authentication:EmailConfirmationUrl"] = confirmationUrl;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static EmailConfirmationService CreateService(
        UserManager<ApplicationUser> users,
        IEmailSender mail,
        IConfiguration? configuration = null,
        SignInManager<ApplicationUser>? signInManager = null,
        IDataProtectionProvider? dataProtectionProvider = null) => new(
            users,
            signInManager ?? CreateSignInManager(users).Object,
            mail,
            configuration ?? CreateConfiguration(),
            Options.Create(new EmailOptions { ApplicationName = "Enterprise CRM" }),
            dataProtectionProvider ?? SharedDataProtectionProvider);

    private static Mock<SignInManager<ApplicationUser>> CreateSignInManager(UserManager<ApplicationUser> userManager) => new(
        userManager,
        Mock.Of<IHttpContextAccessor>(),
        Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(),
        Options.Create(new IdentityOptions()),
        Mock.Of<Microsoft.Extensions.Logging.ILogger<SignInManager<ApplicationUser>>>(),
        Mock.Of<IAuthenticationSchemeProvider>(),
        Mock.Of<IUserConfirmation<ApplicationUser>>());

    private static Mock<UserManager<ApplicationUser>> CreateUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new Mock<UserManager<ApplicationUser>>(
            store.Object,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<UserManager<ApplicationUser>>>());
    }
}
