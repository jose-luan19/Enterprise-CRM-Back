using System.Reflection;
using System.Security.Claims;
using Application.Exceptions;
using Application.Interfaces.Authentication;
using Application.Interfaces.Store;
using Application.Models.Authentication.External;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication.External;
using Infrastructure.Identity.Services.Authentication.External.Interfaces;
using Infrastructure.Identity.Services.Authentication.External.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Infrastructure.Identity.Services.Authentication.External;

public sealed class ExternalAuthenticationServiceTests
{
    [Fact]
    public async Task CompleteLoginAsync_ReturnsProviderErrorAndClearsExternalCookie()
    {
        var fixture = new Fixture();

        var result = await fixture.Service.CompleteLoginAsync("provider unavailable", TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal("external_provider_error", result.Error);
        fixture.Authentication.Verify(x => x.SignOutAsync(fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
        fixture.SignIn.Verify(x => x.GetExternalLoginInfoAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_ReturnsUnavailableWhenExternalInformationIsMissing()
    {
        var fixture = new Fixture();
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync((ExternalLoginInfo?)null);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("external_login_information_unavailable", result.Error);
        fixture.Authentication.Verify(x => x.SignOutAsync(fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_RejectsUnsupportedProvider()
    {
        var fixture = new Fixture();
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>()))
            .ReturnsAsync(CreateExternalInfo("Microsoft"));

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("unsupported_provider", result.Error);
        fixture.Users.Verify(x => x.FindByLoginAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_RequiresVerifiedProviderEmail()
    {
        var fixture = new Fixture();
        var externalInfo = CreateExternalInfo("Google");
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync((ApplicationUser?)null);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync("Google", "provider-key", false, false))
            .ReturnsAsync(SignInResult.Failed);
        fixture.ProviderEmail.Setup(x => x.GetVerifiedEmailAsync(externalInfo, TestContext.Current.CancellationToken))
            .ReturnsAsync((string?)null);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("verified_email_required", result.Error);
        fixture.ProviderEmail.Verify(x => x.GetVerifiedEmailAsync(externalInfo, TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_SignsInAlreadyLinkedAccountAndKeepsLocalReturnUrl()
    {
        var fixture = new Fixture();
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Casey", LastName = "Jones", Email = "casey@example.test" };
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["returnUrl"] = "/customers" });
        var externalInfo = CreateExternalInfo("Google", properties);
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync("Google", "provider-key", false, false))
            .ReturnsAsync(SignInResult.Success);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("/customers", result.ReturnUrl);
        Assert.Null(result.Error);
        fixture.Authentication.Verify(x => x.SignOutAsync(fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_DoesNotSignOutSchemeWhenHttpContextIsNull()
    {
        var fixture = new Fixture();
        fixture.HttpContextAccessor.Setup(x => x.HttpContext).Returns((Microsoft.AspNetCore.Http.HttpContext?)null);

        var result = await fixture.Service.CompleteLoginAsync("remote error", TestContext.Current.CancellationToken);

        Assert.Equal("external_provider_error", result.Error);
        fixture.Authentication.Verify(x => x.SignOutAsync(
            It.IsAny<Microsoft.AspNetCore.Http.HttpContext>(),
            It.IsAny<string>(),
            It.IsAny<AuthenticationProperties>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_SupportsGitHubAndNullAuthenticationProperties()
    {
        var fixture = new Fixture();
        var user = CreateUser();
        var externalInfo = CreateExternalInfo("GitHub", claims: [new Claim(ClaimTypes.Name, "Git Hub")], providerKey: "gh-key");
        externalInfo.AuthenticationProperties = null;
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);
        fixture.Users.Setup(x => x.FindByLoginAsync("GitHub", "gh-key")).ReturnsAsync(user);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync("GitHub", "gh-key", false, false))
            .ReturnsAsync(SignInResult.Success);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("/", result.ReturnUrl);
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData(" ", "/")]
    [InlineData(null, "/")]
    [InlineData("https://evil.example/path", "/")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("/dashboard?tab=1", "/dashboard?tab=1")]
    public async Task CompleteLoginAsync_NormalizesReturnUrl(string? returnUrl, string expectedReturnUrl)
    {
        var fixture = new Fixture();
        var user = CreateUser();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["returnUrl"] = returnUrl });
        var externalInfo = CreateExternalInfo("Google", properties);
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync("Google", "provider-key", false, false))
            .ReturnsAsync(SignInResult.Success);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal(expectedReturnUrl, result.ReturnUrl);
    }

    [Fact]
    public void IsLocalReturnUrl_RejectsNullAndWhitespaceInputs()
    {
        var method = typeof(ExternalAuthenticationService).GetMethod(
            "IsLocalReturnUrl", BindingFlags.NonPublic | BindingFlags.Static)!;

        Assert.False((bool)method.Invoke(null, [null])!);
        Assert.False((bool)method.Invoke(null, [""])!);
        Assert.False((bool)method.Invoke(null, ["   "])!);
    }

    [Fact]
    public async Task CompleteLoginAsync_SignInSucceededWithRegistrationIdAndMissingUserSignsOut()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "reg-1" });
        var externalInfo = CreateExternalInfo("Google", properties);
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync((ApplicationUser?)null);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync("Google", "provider-key", false, false))
            .ReturnsAsync(SignInResult.Success);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("external_login_information_unavailable", result.Error);
        fixture.SignIn.Verify(x => x.SignOutAsync(), Times.Once);
        fixture.ExternalRegistration.Verify(x => x.RegisterAsync(
            It.IsAny<ExternalRegistrationRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("existing@example.test")]
    [InlineData(null)]
    public async Task CompleteLoginAsync_SignInSucceededWithRegistrationIdCompletesExistingUserRegistration(
        string? email)
    {
        var fixture = new Fixture();
        var user = CreateUser();
        user.Email = email;
        var properties = new AuthenticationProperties(new Dictionary<string, string?>
        {
            ["registrationId"] = "reg-1",
            ["returnUrl"] = "/welcome"
        });
        var externalInfo = CreateExternalInfo("Google", properties);
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync("Google", "provider-key", false, false))
            .ReturnsAsync(SignInResult.Success);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("/welcome", result.ReturnUrl);
        fixture.RegistrationStore.Verify(x => x.ConsumeAsync(
            "reg-1", TestContext.Current.CancellationToken), Times.Once);
        fixture.ExternalRegistration.Verify(x => x.RegisterAsync(
            It.Is<ExternalRegistrationRequest>(r =>
                r.ExistingUserId == user.Id &&
                r.Provider == "Google" &&
                r.ProviderKey == "provider-key" &&
                r.Email == (email ?? string.Empty) &&
                r.FirstName == user.FirstName &&
                r.LastName == user.LastName &&
                r.OrganizationName == "Acme Corp" &&
                r.Document == "DOC-REG"),
            TestContext.Current.CancellationToken), Times.Once);
        fixture.SignIn.Verify(x => x.SignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
        fixture.SignIn.Verify(x => x.SignOutAsync(), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_RegistrationDataExpiredForExistingUserSignsOutAndFails()
    {
        var fixture = new Fixture();
        var user = CreateUser();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "expired-reg" });
        var externalInfo = CreateExternalInfo("Google", properties);
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync("Google", "provider-key", false, false))
            .ReturnsAsync(SignInResult.Success);
        fixture.RegistrationStore.Setup(x => x.ConsumeAsync(
                "expired-reg", TestContext.Current.CancellationToken))
            .ReturnsAsync((ExternalRegistrationData?)null);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal("registration_expired", result.Error);
        fixture.SignIn.Verify(x => x.SignOutAsync(), Times.Once);
        fixture.Authentication.Verify(x => x.SignOutAsync(
            fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_ReturnsAccountLockedWhenExternalSignInLockedOut()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.LockedOut);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("account_locked", result.Error);
        fixture.ProviderEmail.Verify(x => x.GetVerifiedEmailAsync(
            It.IsAny<ExternalLoginInfo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_ReturnsTwoFactorRequiredWhenExternalSignInRequiresTwoFactor()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.TwoFactorRequired);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("two_factor_required", result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task CompleteLoginAsync_RejectsMissingOrWhitespaceVerifiedEmail(string? providerEmail)
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        fixture.ProviderEmail.Setup(x => x.GetVerifiedEmailAsync(
                It.IsAny<ExternalLoginInfo>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(providerEmail);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("verified_email_required", result.Error);
    }

    [Fact]
    public async Task CompleteLoginAsync_ReturnsAccountNotAllowedWhenSignInNotAllowedAndEmailConfirmed()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.NotAllowed);
        var user = CreateUser();
        user.EmailConfirmed = true;
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("account_not_allowed", result.Error);
        fixture.Users.Verify(x => x.IsLockedOutAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_NotAllowedWithUnconfirmedEmailContinuesToConfirmationFlow()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.NotAllowed);
        var user = CreateUser();
        user.EmailConfirmed = false;
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("email_confirmation_required", result.Error);
        fixture.EmailConfirmation.Verify(x => x.SendExternalAccountLinkConfirmationAsync(
            user.Id, "Google", "provider-key", user.Email!,
            TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_ExistingUserLockedOutReturnsAccountLocked()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        var user = CreateUser();
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        fixture.Users.Setup(x => x.IsLockedOutAsync(user)).ReturnsAsync(true);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("account_locked", result.Error);
        fixture.Users.Verify(x => x.GetTwoFactorEnabledAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_ExistingUserWithTwoFactorReturnsTwoFactorRequired()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        var user = CreateUser();
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        fixture.Users.Setup(x => x.IsLockedOutAsync(user)).ReturnsAsync(false);
        fixture.Users.Setup(x => x.GetTwoFactorEnabledAsync(user)).ReturnsAsync(true);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("two_factor_required", result.Error);
        fixture.EmailConfirmation.Verify(x => x.SendExternalAccountLinkConfirmationAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_UnconfirmedExistingUserSendsConfirmationAndClearsCookie()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        var user = CreateUser();
        user.EmailConfirmed = false;
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal("email_confirmation_required", result.Error);
        fixture.Authentication.Verify(x => x.SignOutAsync(
            fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_UnconfirmedExistingUserClearsCookieWhenConfirmationEmailThrows()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        var user = CreateUser();
        user.EmailConfirmed = false;
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        fixture.EmailConfirmation.Setup(x => x.SendExternalAccountLinkConfirmationAsync(
                user.Id, "Google", "provider-key", user.Email!, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new EmailConfirmationException("send failed", 400));

        await Assert.ThrowsAsync<EmailConfirmationException>(() =>
            fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken));

        fixture.Authentication.Verify(x => x.SignOutAsync(
            fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_ExistingUserRejectsLoginLinkedToDifferentUser()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        var user = CreateUser();
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key"))
            .ReturnsAsync(new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Other", LastName = "Person" });

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("external_account_link_failed", result.Error);
        fixture.Users.Verify(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_ExistingUserReturnsLinkFailureWhenAddLoginFails()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        var user = CreateUser();
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync((ApplicationUser?)null);
        fixture.Users.Setup(x => x.AddLoginAsync(user, It.IsAny<UserLoginInfo>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "add login failed" }));

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("external_account_link_failed", result.Error);
        fixture.SignIn.Verify(x => x.SignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_ExistingUserAlreadyLinkedToSameUserSignsInWithoutAddLogin()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        var user = CreateUser();
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        fixture.Users.Verify(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()), Times.Never);
        fixture.SignIn.Verify(x => x.SignInAsync(user, false, "Google"), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_ExistingUserLinksLoginAndSignsInWhenNoRegistrationPending()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.Failed);
        var user = CreateUser();
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync((ApplicationUser?)null);
        fixture.Users.Setup(x => x.AddLoginAsync(user, It.IsAny<UserLoginInfo>())).ReturnsAsync(IdentityResult.Success);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("/", result.ReturnUrl);
        fixture.Users.Verify(x => x.AddLoginAsync(
            user, It.Is<UserLoginInfo>(l => l.LoginProvider == "Google" && l.ProviderKey == "provider-key")), Times.Once);
        fixture.SignIn.Verify(x => x.SignInAsync(user, false, "Google"), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_ExistingUserWithPendingRegistrationFailureSkipsFinalSignIn()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "expired-reg" });
        var externalInfo = CreateExternalInfo("Google", properties);
        SetupExternalSignIn(fixture, SignInResult.Failed, externalInfo);
        var user = CreateUser();
        fixture.Users.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);
        fixture.RegistrationStore.Setup(x => x.ConsumeAsync(
                "expired-reg", It.IsAny<CancellationToken>()))
            .ReturnsAsync((ExternalRegistrationData?)null);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal("registration_expired", result.Error);
        fixture.SignIn.Verify(x => x.SignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<bool>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_ExistingUserWithPendingRegistrationSuccessSignsInAndUsesFallbackNames()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "reg-ok" });
        var externalInfo = CreateExternalInfo("Google", properties);
        SetupExternalSignIn(fixture, SignInResult.Failed, externalInfo);
        var user = CreateUser();
        user.FirstName = null!;
        user.LastName = null!;
        user.Email = null;
        fixture.Users.Setup(x => x.FindByEmailAsync("casey@example.test")).ReturnsAsync(user);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        fixture.ExternalRegistration.Verify(x => x.RegisterAsync(
            It.Is<ExternalRegistrationRequest>(r =>
                r.ExistingUserId == user.Id &&
                r.Email == "casey@example.test"),
            TestContext.Current.CancellationToken), Times.Once);
        fixture.SignIn.Verify(x => x.SignInAsync(user, false, "Google"), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_NewUserWhenSignInNotAllowedReturnsAccountNotAllowed()
    {
        var fixture = new Fixture();
        SetupExternalSignIn(fixture, SignInResult.NotAllowed);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("account_not_allowed", result.Error);
    }

    [Fact]
    public async Task CompleteLoginAsync_NewUserWithoutRegistrationIdReturnsRegistrationRequired()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = " " });
        SetupExternalSignIn(fixture, SignInResult.Failed, CreateExternalInfo("Google", properties));

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal("registration_required", result.Error);
    }

    [Fact]
    public async Task CompleteLoginAsync_NewUserWithSingleWordNameRequestsProfileCompletion()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?>
        {
            ["registrationId"] = "reg-1",
            ["returnUrl"] = "/finish"
        });
        var externalInfo = CreateExternalInfo("Google", properties,
            claims: [new Claim(ClaimTypes.Name, "SingleName")]);
        SetupExternalSignIn(fixture, SignInResult.Failed, externalInfo);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.True(result.RequiresProfileCompletion);
        Assert.Null(result.Error);
        Assert.Equal("/finish", result.ReturnUrl);
        fixture.ExternalRegistration.Verify(x => x.RegisterAsync(
            It.IsAny<ExternalRegistrationRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteLoginAsync_NewUserWithGivenNameOnlyAndNoFullNameRequestsProfileCompletion()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "reg-1" });
        var externalInfo = CreateExternalInfo("Google", properties,
            claims: [new Claim(ClaimTypes.GivenName, "Casey"), new Claim(ClaimTypes.Surname, " ")]);
        SetupExternalSignIn(fixture, SignInResult.Failed, externalInfo);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.RequiresProfileCompletion);
    }

    [Fact]
    public async Task CompleteLoginAsync_NewUserUsesTrimmedGivenAndSurnameClaims()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "reg-1" });
        var externalInfo = CreateExternalInfo("Google", properties,
            claims: [new Claim(ClaimTypes.GivenName, "  Jane  "), new Claim(ClaimTypes.Surname, "  Doe  ")]);
        SetupExternalSignIn(fixture, SignInResult.Failed, externalInfo);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        fixture.ExternalRegistration.Verify(x => x.RegisterAsync(
            It.Is<ExternalRegistrationRequest>(r => r.FirstName == "Jane" && r.LastName == "Doe"),
            TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_NewUserSplitsFullNameClaimWhenGivenNameMissing()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "reg-1" });
        var externalInfo = CreateExternalInfo("Google", properties,
            claims: [new Claim(ClaimTypes.Name, "John Doe")]);
        SetupExternalSignIn(fixture, SignInResult.Failed, externalInfo);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        fixture.ExternalRegistration.Verify(x => x.RegisterAsync(
            It.Is<ExternalRegistrationRequest>(r => r.FirstName == "John" && r.LastName == "Doe"),
            TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_NewUserWithExpiredRegistrationReturnsExpiredAndClearsCookie()
    {
        var fixture = new Fixture();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "missing-reg" });
        var externalInfo = CreateExternalInfo("Google", properties);
        SetupExternalSignIn(fixture, SignInResult.Failed, externalInfo);
        fixture.RegistrationStore.Setup(x => x.ConsumeAsync(
                "missing-reg", It.IsAny<CancellationToken>()))
            .ReturnsAsync((ExternalRegistrationData?)null);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal("registration_expired", result.Error);
        fixture.SignIn.Verify(x => x.SignOutAsync(), Times.Never);
        fixture.Authentication.Verify(x => x.SignOutAsync(
            fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_NewUserCompletesRegistrationAndSignsInNewUser()
    {
        var fixture = new Fixture();
        var newUser = CreateUser();
        fixture.Users.Setup(x => x.FindByIdAsync(fixture.RegisteredUserId.ToString())).ReturnsAsync(newUser);
        var properties = new AuthenticationProperties(new Dictionary<string, string?>
        {
            ["registrationId"] = "reg-new",
            ["returnUrl"] = "/dashboard"
        });
        var externalInfo = CreateExternalInfo("Google", properties);
        SetupExternalSignIn(fixture, SignInResult.Failed, externalInfo);

        var result = await fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("/dashboard", result.ReturnUrl);
        fixture.Users.Verify(x => x.FindByIdAsync(fixture.RegisteredUserId.ToString()), Times.Once);
        fixture.SignIn.Verify(x => x.SignInAsync(newUser, false, "Google"), Times.Once);
    }

    [Theory]
    [InlineData("", "Doe")]
    [InlineData("Jane", "")]
    [InlineData(" ", "Doe")]
    [InlineData("Jane", " ")]
    public async Task CompleteProfileAsync_RejectsInvalidNames(string firstName, string lastName)
    {
        var fixture = new Fixture();

        var result = await fixture.Service.CompleteProfileAsync(
            firstName, lastName, TestContext.Current.CancellationToken);

        Assert.Equal("invalid_profile", result.Error);
        fixture.SignIn.Verify(x => x.GetExternalLoginInfoAsync(It.IsAny<string>()), Times.Never);
        fixture.Authentication.Verify(x => x.SignOutAsync(
            It.IsAny<Microsoft.AspNetCore.Http.HttpContext>(), It.IsAny<string>(), It.IsAny<AuthenticationProperties>()), Times.Never);
    }

    [Fact]
    public async Task CompleteProfileAsync_ReturnsUnavailableWhenExternalInformationMissing()
    {
        var fixture = new Fixture();
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync((ExternalLoginInfo?)null);

        var result = await fixture.Service.CompleteProfileAsync(
            "Jane", "Doe", TestContext.Current.CancellationToken);

        Assert.Equal("external_login_information_unavailable", result.Error);
        fixture.Authentication.Verify(x => x.SignOutAsync(
            fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [Fact]
    public async Task CompleteProfileAsync_RejectsUnsupportedProvider()
    {
        var fixture = new Fixture();
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>()))
            .ReturnsAsync(CreateExternalInfo("Facebook"));

        var result = await fixture.Service.CompleteProfileAsync(
            "Jane", "Doe", TestContext.Current.CancellationToken);

        Assert.Equal("unsupported_provider", result.Error);
    }

    [Theory]
    [InlineData("null_properties")]
    [InlineData("missing_key")]
    [InlineData("null_value")]
    [InlineData("whitespace_value")]
    public async Task CompleteProfileAsync_RequiresRegistrationId(string variant)
    {
        var fixture = new Fixture();
        AuthenticationProperties? properties = variant switch
        {
            "null_properties" => null,
            "missing_key" => new AuthenticationProperties(),
            "null_value" => new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = null }),
            "whitespace_value" => new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = " " }),
            _ => throw new ArgumentOutOfRangeException(nameof(variant))
        };
        var externalInfo = CreateExternalInfo("Google", properties);
        if (variant == "null_properties")
        {
            externalInfo.AuthenticationProperties = null;
        }
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);

        var result = await fixture.Service.CompleteProfileAsync(
            "Jane", "Doe", TestContext.Current.CancellationToken);

        Assert.Equal("registration_required", result.Error);
        fixture.ProviderEmail.Verify(x => x.GetVerifiedEmailAsync(
            It.IsAny<ExternalLoginInfo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteProfileAsync_RequiresVerifiedEmail()
    {
        var fixture = new Fixture();
        fixture.ProviderEmail.Setup(x => x.GetVerifiedEmailAsync(
                It.IsAny<ExternalLoginInfo>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("  ");

        var result = await fixture.Service.CompleteProfileAsync(
            "Jane", "Doe", TestContext.Current.CancellationToken);

        Assert.Equal("verified_email_required", result.Error);
    }

    [Fact]
    public async Task CompleteProfileAsync_RejectsWhenAccountAlreadyExistsForEmail()
    {
        var fixture = new Fixture();
        fixture.Users.Setup(x => x.FindByEmailAsync("casey@example.test")).ReturnsAsync(CreateUser());

        var result = await fixture.Service.CompleteProfileAsync(
            "Jane", "Doe", TestContext.Current.CancellationToken);

        Assert.Equal("account_already_exists", result.Error);
        fixture.ExternalRegistration.Verify(x => x.RegisterAsync(
            It.IsAny<ExternalRegistrationRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CompleteProfileAsync_CompletesRegistrationForValidNewProfile()
    {
        var fixture = new Fixture();
        var newUser = CreateUser();
        fixture.Users.Setup(x => x.FindByIdAsync(fixture.RegisteredUserId.ToString())).ReturnsAsync(newUser);

        var result = await fixture.Service.CompleteProfileAsync(
            "Jane", "Doe", TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("/", result.ReturnUrl);
        fixture.ExternalRegistration.Verify(x => x.RegisterAsync(
            It.Is<ExternalRegistrationRequest>(r =>
                r.ExistingUserId == null &&
                r.FirstName == "Jane" &&
                r.LastName == "Doe" &&
                r.Email == "casey@example.test" &&
                r.OrganizationName == "Acme Corp" &&
                r.Document == "DOC-REG"),
            TestContext.Current.CancellationToken), Times.Once);
        fixture.SignIn.Verify(x => x.SignInAsync(newUser, false, "Google"), Times.Once);
    }

    [Fact]
    public async Task CompleteProfileAsync_ThrowsWhenNewlyRegisteredUserCannotBeFound()
    {
        var fixture = new Fixture();
        fixture.Users.Setup(x => x.FindByIdAsync(fixture.RegisteredUserId.ToString())).ReturnsAsync((ApplicationUser?)null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Service.CompleteProfileAsync("Jane", "Doe", TestContext.Current.CancellationToken));

        Assert.Equal("The newly registered user could not be found.", exception.Message);
        fixture.SignIn.Verify(x => x.SignOutAsync(), Times.Never);
        fixture.Authentication.Verify(x => x.SignOutAsync(
            fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    [Fact]
    public async Task CompleteLoginAsync_RegistrationFailureForExistingUserSignsOutAndRethrows()
    {
        var fixture = new Fixture();
        var user = CreateUser();
        var properties = new AuthenticationProperties(new Dictionary<string, string?> { ["registrationId"] = "reg-throw" });
        var externalInfo = CreateExternalInfo("Google", properties);
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(externalInfo);
        fixture.Users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync("Google", "provider-key", false, false))
            .ReturnsAsync(SignInResult.Success);
        fixture.ExternalRegistration.Setup(x => x.RegisterAsync(
                It.IsAny<ExternalRegistrationRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database failure"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Service.CompleteLoginAsync(null, TestContext.Current.CancellationToken));

        Assert.Equal("database failure", exception.Message);
        fixture.SignIn.Verify(x => x.SignOutAsync(), Times.Once);
        fixture.Authentication.Verify(x => x.SignOutAsync(
            fixture.Context, IdentityConstants.ExternalScheme, It.IsAny<AuthenticationProperties>()), Times.Once);
    }

    private static ApplicationUser CreateUser() => new()
    {
        Id = Guid.NewGuid(),
        FirstName = "Casey",
        LastName = "Jones",
        Email = "casey@example.test",
        EmailConfirmed = true
    };

    private static void SetupExternalSignIn(
        Fixture fixture,
        SignInResult signInResult,
        ExternalLoginInfo? externalInfo = null)
    {
        var info = externalInfo ?? CreateExternalInfo("Google");
        fixture.SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>())).ReturnsAsync(info);
        fixture.SignIn.Setup(x => x.ExternalLoginSignInAsync(
                info.LoginProvider, info.ProviderKey, false, false))
            .ReturnsAsync(signInResult);
    }

    private static ExternalLoginInfo CreateExternalInfo(
        string provider,
        AuthenticationProperties? properties = null,
        IEnumerable<Claim>? claims = null,
        string providerKey = "provider-key")
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            claims ?? [new Claim(ClaimTypes.Name, "Casey Jones")], "external"));
        var info = new ExternalLoginInfo(principal, provider, providerKey, provider)
        {
            AuthenticationProperties = properties ?? new AuthenticationProperties()
        };
        return info;
    }

    private sealed class Fixture
    {
        public Fixture()
        {
            Users = CreateUserManager();
            SignIn = CreateSignInManager(Users.Object);
            Authentication = new Mock<Microsoft.AspNetCore.Authentication.IAuthenticationService>();
            Context = new DefaultHttpContext
            {
                RequestServices = new ServiceCollection()
                    .AddSingleton(Authentication.Object)
                    .BuildServiceProvider()
            };
            HttpContextAccessor = new Mock<IHttpContextAccessor>();
            HttpContextAccessor.Setup(x => x.HttpContext).Returns(Context);
            ProviderEmail = new Mock<IExternalProviderEmailService>();
            RegistrationStore = new Mock<IExternalRegistrationStore>();
            EmailConfirmation = new Mock<IEmailConfirmationService>();
            ExternalRegistration = new Mock<IExternalRegistrationService>();

            SignIn.Setup(x => x.GetExternalLoginInfoAsync(It.IsAny<string>()))
                .ReturnsAsync(CreateExternalInfo("Google", new AuthenticationProperties(
                    new Dictionary<string, string?> { ["registrationId"] = "default-reg" })));
            SignIn.Setup(x => x.ExternalLoginSignInAsync(
                    It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>()))
                .ReturnsAsync(SignInResult.Failed);
            ProviderEmail.Setup(x => x.GetVerifiedEmailAsync(
                    It.IsAny<ExternalLoginInfo>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("casey@example.test");
            Users.Setup(x => x.FindByIdAsync(It.IsAny<string>()))
                .ReturnsAsync((string id) => new ApplicationUser
                {
                    Id = Guid.TryParse(id, out var parsedId) ? parsedId : Guid.NewGuid(),
                    FirstName = "New",
                    LastName = "User",
                    Email = "new@example.test"
                });
            Users.Setup(x => x.FindByLoginAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync((ApplicationUser?)null);
            Users.Setup(x => x.FindByEmailAsync(It.IsAny<string>()))
                .ReturnsAsync((ApplicationUser?)null);
            Users.Setup(x => x.IsLockedOutAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(false);
            Users.Setup(x => x.GetTwoFactorEnabledAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(false);
            Users.Setup(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()))
                .ReturnsAsync(IdentityResult.Success);
            RegistrationStore.Setup(x => x.ConsumeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ExternalRegistrationData("Acme Corp", "DOC-REG"));
            ExternalRegistration.Setup(x => x.RegisterAsync(
                    It.IsAny<ExternalRegistrationRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ExternalRegistrationResult(RegisteredUserId, true));

            Service = new ExternalAuthenticationService(
                SignIn.Object,
                Users.Object,
                HttpContextAccessor.Object,
                RegistrationStore.Object,
                ProviderEmail.Object,
                EmailConfirmation.Object,
                ExternalRegistration.Object);
        }

        public Guid RegisteredUserId { get; } = Guid.NewGuid();
        public Mock<UserManager<ApplicationUser>> Users { get; }
        public Mock<SignInManager<ApplicationUser>> SignIn { get; }
        public Mock<Microsoft.AspNetCore.Authentication.IAuthenticationService> Authentication { get; }
        public DefaultHttpContext Context { get; }
        public Mock<IHttpContextAccessor> HttpContextAccessor { get; }
        public Mock<IExternalProviderEmailService> ProviderEmail { get; }
        public Mock<IExternalRegistrationStore> RegistrationStore { get; }
        public Mock<IEmailConfirmationService> EmailConfirmation { get; }
        public Mock<IExternalRegistrationService> ExternalRegistration { get; }
        public ExternalAuthenticationService Service { get; }
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManager() => new(
        new Mock<IUserStore<ApplicationUser>>().Object,
        Options.Create(new IdentityOptions()),
        new PasswordHasher<ApplicationUser>(),
        Array.Empty<IUserValidator<ApplicationUser>>(),
        Array.Empty<IPasswordValidator<ApplicationUser>>(),
        new UpperInvariantLookupNormalizer(),
        new IdentityErrorDescriber(),
        null!,
        Mock.Of<Microsoft.Extensions.Logging.ILogger<UserManager<ApplicationUser>>>());

    private static Mock<SignInManager<ApplicationUser>> CreateSignInManager(UserManager<ApplicationUser> userManager) => new(
        userManager,
        Mock.Of<IHttpContextAccessor>(),
        Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(),
        Options.Create(new IdentityOptions()),
        Mock.Of<Microsoft.Extensions.Logging.ILogger<SignInManager<ApplicationUser>>>(),
        Mock.Of<IAuthenticationSchemeProvider>(),
        Mock.Of<IUserConfirmation<ApplicationUser>>());
}
