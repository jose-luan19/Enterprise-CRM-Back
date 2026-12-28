using Application.Exceptions;
using Application.Features.Authentication.ExternalLogin.Commands;
using Application.Interfaces.Store;
using Application.Models.Authentication.External;
using Enterprise_CRM_Back.Controllers;
using Infrastructure.Identity.Models;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace UnitTests.API.Controllers;

public sealed class ExternalAuthenticationControllerTests
{
    private readonly Mock<ISender> _sender = new();
    private readonly Mock<IExternalRegistrationStore> _registrationStore = new();
    private readonly Mock<SignInManager<ApplicationUser>> _signInManager;
    private readonly IDataProtectionProvider _dataProtectionProvider = new EphemeralDataProtectionProvider();
    private readonly ExternalAuthenticationController _controller;

    public ExternalAuthenticationControllerTests()
    {
        _signInManager = CreateSignInManager();
        var configuration = CreateConfiguration("https://frontend.example.test/");
        _controller = CreateController(configuration, _signInManager.Object);
    }

    [Fact]
    public async Task Callback_SuccessWithLocalReturnUrl_RedirectsToFrontendPath()
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(true, false, "/customers", null));

        var result = Assert.IsType<RedirectResult>(await _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/customers", result.Url);
    }

    [Theory]
    [InlineData("//evil.example.test")]
    [InlineData("/\\evil.example.test")]
    [InlineData("https://evil.example.test")]
    [InlineData("customers")]
    [InlineData("   ")]
    public async Task Callback_SuccessWithUnsafeOrInvalidReturnUrl_FallsBackToFrontendRoot(string returnUrl)
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(true, false, returnUrl, null));

        var result = Assert.IsType<RedirectResult>(await _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/", result.Url);
    }

    [Fact]
    public async Task Callback_SuccessWithRootReturnUrl_RedirectsToFrontendRoot()
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(true, false, "/", null));

        var result = Assert.IsType<RedirectResult>(await _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/", result.Url);
    }

    [Fact]
    public async Task Callback_SuccessWithHttpFrontendBaseUrl_UsesHttpScheme()
    {
        var httpContext = new DefaultHttpContext();
        var controller = CreateController(
            CreateConfiguration("http://localhost:5173"), _signInManager.Object, httpContext);
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(true, false, "/home", null));

        var result = Assert.IsType<RedirectResult>(await controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("http://localhost:5173/home", result.Url);
    }

    [Fact]
    public async Task Callback_WhenNonBusinessConflictExceptionThrown_PropagatesWithoutSigningOut()
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("unexpected failure"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("unexpected failure", exception.Message);
    }

    [Fact]
    public async Task Callback_SuccessWithNullReturnUrl_FallsBackToFrontendRoot()
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(true, false, null, null));

        var result = Assert.IsType<RedirectResult>(await _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/", result.Url);
    }

    [Fact]
    public async Task Callback_WhenProfileCompletionIsRequired_RedirectsWithSafeReturnUrl()
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(false, true, "/setup", "registration_required"));

        var result = Assert.IsType<RedirectResult>(await _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/complete-profile?returnUrl=%2Fsetup", result.Url);
    }

    [Fact]
    public async Task Callback_WhenProfileCompletionRequiredWithoutReturnUrl_UsesRootReturnUrl()
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(false, true, null, "registration_required"));

        var result = Assert.IsType<RedirectResult>(await _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/complete-profile?returnUrl=%2F", result.Url);
    }

    [Fact]
    public async Task Callback_WhenExternalLoginFails_RedirectsWithErrorCode()
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(false, false, null, "account_already_exists"));

        var result = Assert.IsType<RedirectResult>(await _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/login?error=account_already_exists", result.Url);
    }

    [Fact]
    public async Task Callback_WhenExternalLoginFailsWithoutError_UsesDefaultErrorCode()
    {
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(false, false, null, null));

        var result = Assert.IsType<RedirectResult>(await _controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/login?error=external_login_failed", result.Url);
    }

    [Fact]
    public async Task Callback_WhenBusinessConflictThrown_SignsOutExternalSchemeAndRedirectsToRegister()
    {
        var authService = new Mock<Microsoft.AspNetCore.Authentication.IAuthenticationService>();
        authService.Setup(item => item.SignOutAsync(
                It.IsAny<HttpContext>(), It.IsAny<string?>(), It.IsAny<AuthenticationProperties?>()))
            .Returns(Task.CompletedTask);
        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(authService.Object)
                .BuildServiceProvider()
        };
        httpContext.Request.Scheme = "https";
        var controller = CreateController(
            CreateConfiguration("https://frontend.example.test"), _signInManager.Object, httpContext);
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BusinessConflictException("invitation_email_mismatch", "Email mismatch."));

        var result = Assert.IsType<RedirectResult>(await controller.Callback(new ExternalLoginCommand(null)));

        Assert.Equal("https://frontend.example.test/register?error=invitation_email_mismatch", result.Url);
        authService.Verify(item => item.SignOutAsync(
            It.IsAny<HttpContext>(),
            IdentityConstants.ExternalScheme,
            It.IsAny<AuthenticationProperties?>()), Times.Once);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("not-a-url")]
    [InlineData("ftp://example.test")]
    [InlineData(null)]
    public async Task Callback_RejectsInvalidFrontendBaseUrl(string? baseUrl)
    {
        var controller = CreateController(CreateConfiguration(baseUrl), _signInManager.Object, _controller.ControllerContext.HttpContext);
        _sender.Setup(item => item.Send(It.IsAny<ExternalLoginCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ExternalLoginResult(true, false, "/", null));

        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Callback(new ExternalLoginCommand(null)));
    }

    [Fact]
    public async Task StartRegistration_RejectsUnsupportedProvider()
    {
        var result = Assert.IsType<BadRequestObjectResult>(await _controller.StartRegistration(
            "Facebook", new ExternalRegistrationData("Org", "DOC"), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(400, result.StatusCode);
        _registrationStore.Verify(store => store.CreateAsync(It.IsAny<ExternalRegistrationData>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("https://evil.example.test")]
    [InlineData("//evil.example.test")]
    [InlineData("")]
    public async Task StartRegistration_RejectsNonLocalReturnUrl(string returnUrl)
    {
        var result = Assert.IsType<BadRequestObjectResult>(await _controller.StartRegistration(
            "Google", new ExternalRegistrationData("Org", "DOC"), returnUrl, TestContext.Current.CancellationToken));

        Assert.Equal(400, result.StatusCode);
        _registrationStore.Verify(store => store.CreateAsync(It.IsAny<ExternalRegistrationData>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(" ", "DOC")]
    [InlineData("Org", " ")]
    public async Task StartRegistration_RejectsInvalidOrganizationData(string organizationName, string document)
    {
        var result = Assert.IsType<BadRequestObjectResult>(await _controller.StartRegistration(
            "Google", new ExternalRegistrationData(organizationName, document), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task StartRegistration_RejectsTooLongOrganizationData()
    {
        var longOrg = new string('a', 201);
        var longDoc = new string('b', 33);

        Assert.IsType<BadRequestObjectResult>(await _controller.StartRegistration(
            "Google", new ExternalRegistrationData(longOrg, "DOC"), cancellationToken: TestContext.Current.CancellationToken));
        Assert.IsType<BadRequestObjectResult>(await _controller.StartRegistration(
            "Google", new ExternalRegistrationData("Org", longDoc), cancellationToken: TestContext.Current.CancellationToken));
        _registrationStore.Verify(store => store.CreateAsync(It.IsAny<ExternalRegistrationData>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Google")]
    [InlineData("GitHub")]
    public async Task StartRegistration_ValidInput_StoresTrimmedDataAndReturnsProtectedAuthorizationUrl(string provider)
    {
        using var source = new CancellationTokenSource();
        _registrationStore.Setup(store => store.CreateAsync(
                It.IsAny<ExternalRegistrationData>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("registration-id-1");

        var result = Assert.IsType<OkObjectResult>(await _controller.StartRegistration(
            provider, new ExternalRegistrationData("  Acme Corp  ", "  DOC-123  "), "/onboarding", source.Token));

        Assert.Equal(200, result.StatusCode);
        _registrationStore.Verify(store => store.CreateAsync(
            It.Is<ExternalRegistrationData>(data => data.OrganizationName == "Acme Corp" && data.Document == "DOC-123"),
            source.Token), Times.Once);

        var authorizationUrl = Assert.IsType<string>(result.Value!.GetType().GetProperty("AuthorizationUrl")!.GetValue(result.Value));
        Assert.NotNull(authorizationUrl);
        Assert.Contains($"/ExternalAuthentication/Login?provider={provider}", authorizationUrl);

        var token = GetQueryValue(authorizationUrl, "registrationToken");
        Assert.False(string.IsNullOrWhiteSpace(token));

        var loginResult = LoginWithSignInManagerSetup(provider, "/onboarding", token);
        var challenge = Assert.IsType<ChallengeResult>(loginResult);
        Assert.Equal("registration-id-1", challenge.Properties!.Items["registrationId"]);
    }

    [Fact]
    public async Task StartRegistration_WhenUrlGenerationReturnsNull_ThrowsInvalidOperationException()
    {
        _registrationStore.Setup(store => store.CreateAsync(It.IsAny<ExternalRegistrationData>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("reg-id");
        _controller.Url = new StubUrlHelper(_ => null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _controller.StartRegistration(
            "Google", new ExternalRegistrationData("Org", "DOC"), "/", TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Login_RejectsUnsupportedProviderAndUnsafeReturnUrl()
    {
        Assert.IsType<BadRequestResult>(_controller.Login("Facebook"));
        Assert.IsType<BadRequestResult>(_controller.Login("Google", "https://evil.example.test"));
        Assert.IsType<BadRequestResult>(_controller.Login("github", "/local"));
    }

    [Theory]
    [InlineData("Google")]
    [InlineData("GitHub")]
    public void Login_ValidProviderWithoutRegistrationToken_ChallengesWithReturnUrl(string provider)
    {
        AuthenticationProperties? captured = null;
        _signInManager.Setup(manager => manager.ConfigureExternalAuthenticationProperties(
                provider, It.IsAny<string>(), It.IsAny<string?>()))
            .Returns(() => new AuthenticationProperties())
            .Callback<string, string, string?>((_, callbackUrl, _) =>
            {
                Assert.False(string.IsNullOrWhiteSpace(callbackUrl));
            });

        var result = _controller.Login(provider, "/dashboard");

        var challenge = Assert.IsType<ChallengeResult>(result);
        Assert.Equal(provider, Assert.Single(challenge.AuthenticationSchemes));
        captured = challenge.Properties!;
        Assert.Equal("/dashboard", captured.Items["returnUrl"]);
        Assert.False(captured.Items.ContainsKey("registrationId"));
    }

    [Fact]
    public void Login_WithTamperedRegistrationToken_ReturnsBadRequest()
    {
        SetupExternalProperties();

        var result = _controller.Login("Google", "/", "not-a-valid-protected-token");

        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public void Login_WithTokenProtectedByDifferentProtector_ReturnsBadRequest()
    {
        SetupExternalProperties();
        var otherProtector = new EphemeralDataProtectionProvider()
            .CreateProtector("EnterpriseCRM.ExternalRegistration.v1")
            .ToTimeLimitedDataProtector();
        var token = otherProtector.Protect("reg-id", TimeSpan.FromMinutes(10));

        var result = _controller.Login("Google", "/", token);

        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public void Login_WithExpiredRegistrationToken_ReturnsBadRequest()
    {
        SetupExternalProperties();
        var protector = _dataProtectionProvider
            .CreateProtector("EnterpriseCRM.ExternalRegistration.v1")
            .ToTimeLimitedDataProtector();
        var expiredToken = protector.Protect("reg-id", TimeSpan.FromMinutes(-5));

        var result = _controller.Login("Google", "/", expiredToken);

        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public void Login_WhenUnprotectReturnsExpiredExpiration_ReturnsBadRequest()
    {
        var expiration = DateTimeOffset.UtcNow.AddMinutes(-1);
        var protector = new Mock<ITimeLimitedDataProtector>();
        protector.Setup(item => item.Unprotect(It.IsAny<byte[]>(), out expiration))
            .Returns(System.Text.Encoding.UTF8.GetBytes("reg-id"));
        var dataProtectionProvider = new Mock<IDataProtectionProvider>();
        dataProtectionProvider.Setup(item => item.CreateProtector(It.IsAny<string>()))
            .Returns(protector.Object);
        var controller = CreateController(
            CreateConfiguration("https://frontend.example.test"),
            _signInManager.Object,
            dataProtectionProvider: dataProtectionProvider.Object);
        SetupExternalProperties();
        var validBase64Token = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("protected"));

        var result = controller.Login("Google", "/dashboard", validBase64Token);

        Assert.IsType<BadRequestResult>(result);
        protector.Verify(item => item.Unprotect(It.IsAny<byte[]>(), out expiration), Times.Once);
    }

    [Fact]
    public void Login_WithFutureRegistrationToken_SetsRegistrationIdAndChallenges()
    {
        SetupExternalProperties();
        var protector = _dataProtectionProvider
            .CreateProtector("EnterpriseCRM.ExternalRegistration.v1")
            .ToTimeLimitedDataProtector();
        var token = protector.Protect("reg-id-99", TimeSpan.FromMinutes(5));

        var result = _controller.Login("Google", "/home", token);

        var challenge = Assert.IsType<ChallengeResult>(result);
        Assert.Equal("reg-id-99", challenge.Properties!.Items["registrationId"]);
        Assert.Equal("/home", challenge.Properties!.Items["returnUrl"]);
        Assert.Equal("Google", Assert.Single(challenge.AuthenticationSchemes));
    }

    [Fact]
    public void Login_WhenCallbackUrlGenerationReturnsNull_ThrowsInvalidOperationException()
    {
        _controller.Url = new StubUrlHelper(_ => null);

        Assert.Throws<InvalidOperationException>(() => _controller.Login("Google"));
    }

    [Fact]
    public void Login_WhitespaceRegistrationToken_IsIgnored()
    {
        SetupExternalProperties();

        var result = _controller.Login("Google", "/", "   ");

        var challenge = Assert.IsType<ChallengeResult>(result);
        Assert.False(challenge.Properties!.Items.ContainsKey("registrationId"));
    }

    private IActionResult LoginWithSignInManagerSetup(string provider, string returnUrl, string? token)
    {
        SetupExternalProperties();
        return _controller.Login(provider, returnUrl, token);
    }

    private void SetupExternalProperties()
    {
        _signInManager.Setup(manager => manager.ConfigureExternalAuthenticationProperties(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>()))
            .Returns(() => new AuthenticationProperties());
    }

    private ExternalAuthenticationController CreateController(
        IConfiguration configuration,
        SignInManager<ApplicationUser> signInManager,
        HttpContext? httpContext = null,
        IDataProtectionProvider? dataProtectionProvider = null)
    {
        var context = httpContext ?? new DefaultHttpContext();
        if (context.Request.Scheme != "https")
            context.Request.Scheme = "https";

        var controller = new ExternalAuthenticationController(
            _sender.Object,
            configuration,
            signInManager,
            _registrationStore.Object,
            dataProtectionProvider ?? _dataProtectionProvider)
        {
            ControllerContext = new ControllerContext(
                new ActionContext(context, new RouteData(), new ControllerActionDescriptor()))
        };
        controller.Url = new StubUrlHelper();
        return controller;
    }

    private static IConfiguration CreateConfiguration(string? baseUrl) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Frontend:BaseUrl"] = baseUrl })
            .Build();

    private static string? GetQueryValue(string url, string key)
    {
        var query = new Uri(url).Query.TrimStart('?');
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && parts[0] == key)
                return Uri.UnescapeDataString(parts[1]);
        }
        return null;
    }

    private static Mock<SignInManager<ApplicationUser>> CreateSignInManager()
    {
        var userManager = new Mock<UserManager<ApplicationUser>>(
            new Mock<IUserStore<ApplicationUser>>().Object,
            Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            Mock.Of<Microsoft.Extensions.Logging.ILogger<UserManager<ApplicationUser>>>());

        return new Mock<SignInManager<ApplicationUser>>(
            userManager.Object,
            Mock.Of<IHttpContextAccessor>(),
            Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(),
            Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
            Mock.Of<Microsoft.Extensions.Logging.ILogger<SignInManager<ApplicationUser>>>(),
            Mock.Of<IAuthenticationSchemeProvider>(),
            Mock.Of<IUserConfirmation<ApplicationUser>>());
    }

    private sealed class StubUrlHelper(Func<UrlActionContext, string?>? onAction = null) : UrlHelper(
        new ActionContext(new DefaultHttpContext(), new RouteData(), new ControllerActionDescriptor()))
    {
        public override string? Action(UrlActionContext actionContext)
        {
            if (onAction is not null)
                return onAction(actionContext);

            var baseUrl = $"{actionContext.Protocol}://localhost/{actionContext.Controller}/{actionContext.Action}";
            if (actionContext.Values is null)
                return baseUrl;

            var values = new RouteValueDictionary(actionContext.Values);
            var query = string.Join("&", values.Select(item =>
                $"{item.Key}={Uri.EscapeDataString(Convert.ToString(item.Value) ?? string.Empty)}"));
            return query.Length == 0 ? baseUrl : $"{baseUrl}?{query}";
        }
    }
}
