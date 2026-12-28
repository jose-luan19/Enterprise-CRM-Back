using System.Security.Claims;
using Enterprise_CRM_Back.Controllers;
using Infrastructure.Identity.Models;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using SignInResult = Microsoft.AspNetCore.Mvc.SignInResult;

namespace UnitTests.API.Controllers;

public sealed class AuthorizationControllerTests
{
    private const string FrontendBaseUrl = "https://frontend.example.test/";

    private readonly Mock<UserManager<ApplicationUser>> _userManager = CreateUserManager();
    private readonly Mock<SignInManager<ApplicationUser>> _signInManager;
    private readonly DefaultHttpContext _httpContext = new();

    public AuthorizationControllerTests()
    {
        _signInManager = CreateSignInManager(_userManager.Object);
        _httpContext.Request.Scheme = "https";
        _httpContext.Request.PathBase = string.Empty;
        _httpContext.Request.Path = "/connect/authorize";
        _httpContext.Request.QueryString = new QueryString("?client_id=crm-client&scope=openid");
        _httpContext.Features.Set(new OpenIddictServerAspNetCoreFeature
        {
            Transaction = new OpenIddictServerTransaction
            {
                Request = new OpenIddictRequest { Scope = "openid profile email crm_api" }
            }
        });
    }

    [Fact]
    public async Task Authorize_WithoutOpenIddictServerRequest_ThrowsInvalidOperationException()
    {
        _httpContext.Features.Set(new OpenIddictServerAspNetCoreFeature());
        var controller = CreateController(FrontendBaseUrl);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Authorize());

        Assert.Equal("The OpenID Connect request cannot be retrieved.", exception.Message);
    }

    [Fact]
    public async Task Authorize_Unauthenticated_RedirectsToFrontendLoginWithReturnUrl()
    {
        SetUser(null, authenticated: false);
        _httpContext.Request.PathBase = "/app";
        var controller = CreateController(FrontendBaseUrl);

        var result = await controller.Authorize();

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.StartsWith("https://frontend.example.test/login?returnUrl=", redirect.Url);
        var encoded = redirect.Url![(redirect.Url.IndexOf("returnUrl=", StringComparison.Ordinal) + "returnUrl=".Length)..];
        Assert.Equal("/app/connect/authorize?client_id=crm-client&scope=openid", Uri.UnescapeDataString(encoded));
    }

    [Theory]
    [InlineData("https://frontend.example.test")]
    [InlineData("http://localhost:5173/")]
    public async Task Authorize_Unauthenticated_SupportsHttpAndHttpsBaseUrls(string baseUrl)
    {
        SetUser(null, authenticated: false);
        var controller = CreateController(baseUrl);

        var result = Assert.IsType<RedirectResult>(await controller.Authorize());

        Assert.StartsWith($"{baseUrl.TrimEnd('/')}/login?returnUrl=", result.Url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-url")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://frontend.example.test")]
    public async Task Authorize_Unauthenticated_RejectsInvalidFrontendBaseUrl(string? baseUrl)
    {
        SetUser(null, authenticated: false);
        var controller = CreateController(baseUrl);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Authorize());

        Assert.Equal("Frontend:BaseUrl must be a valid HTTP or HTTPS URL.", exception.Message);
    }

    [Fact]
    public async Task Authorize_WhenUserHasNoIdentity_RedirectsToFrontendLogin()
    {
        _httpContext.User = new ClaimsPrincipal();
        var controller = CreateController(FrontendBaseUrl);

        var result = await controller.Authorize();

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.StartsWith("https://frontend.example.test/login?returnUrl=", redirect.Url);
    }

    [Fact]
    public async Task Authorize_AuthenticatedUserNotFound_ReturnsForbidWithOpenIddictScheme()
    {
        SetUser(null, authenticated: true);
        _userManager.Setup(manager => manager.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
            .ReturnsAsync((ApplicationUser?)null);
        var controller = CreateController(FrontendBaseUrl);

        var result = await controller.Authorize();

        var forbid = Assert.IsType<ForbidResult>(result);
        Assert.Equal(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, Assert.Single(forbid.AuthenticationSchemes));
        _signInManager.Verify(manager => manager.CreateUserPrincipalAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [Fact]
    public async Task Authorize_AuthenticatedUserWithAllScopes_SignsInWithClaimsScopesResourcesAndDestinations()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "alice", Email = "alice@example.test", FirstName = "Alice", LastName = "Test" };
        SetUser(user, authenticated: true);
        _userManager.Setup(manager => manager.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _userManager.Setup(manager => manager.GetUserIdAsync(user)).ReturnsAsync(user.Id.ToString());
        _userManager.Setup(manager => manager.GetUserNameAsync(user)).ReturnsAsync("alice");
        _userManager.Setup(manager => manager.GetEmailAsync(user)).ReturnsAsync("alice@example.test");
        _signInManager.Setup(manager => manager.CreateUserPrincipalAsync(user))
            .ReturnsAsync(() => new ClaimsPrincipal(new ClaimsIdentity([new Claim("amr", "pwd")], "TestAuth")));
        var controller = CreateController(FrontendBaseUrl);

        var result = await controller.Authorize();

        var signIn = Assert.IsType<SignInResult>(result);
        Assert.Equal(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, signIn.AuthenticationScheme);

        var principal = signIn.Principal;
        Assert.Equal(user.Id.ToString(), principal.GetClaim(OpenIddictConstants.Claims.Subject));
        Assert.Equal("alice", principal.GetClaim(OpenIddictConstants.Claims.Name));
        Assert.Equal("alice@example.test", principal.GetClaim(OpenIddictConstants.Claims.Email));
        Assert.Equal(
            new[] { "crm_api", "email", "openid", "profile" },
            principal.GetScopes().OrderBy(scope => scope, StringComparer.Ordinal).ToArray());
        Assert.Contains("crm_api", principal.GetResources());

        AssertDestinations(principal, OpenIddictConstants.Claims.Subject, expectedCount: 2);
        AssertDestinations(principal, OpenIddictConstants.Claims.Name, expectedCount: 2);
        AssertDestinations(principal, OpenIddictConstants.Claims.Email, expectedCount: 2);
        AssertDestinations(principal, "amr", expectedCount: 0);
    }

    [Fact]
    public async Task Authorize_WithoutCrmApiScope_DoesNotSetResourcesAndOmitsEmailClaimWhenEmpty()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "bob", FirstName = "Bob", LastName = "Test" };
        SetUser(user, authenticated: true);
        SetOpenIddictRequestScope("openid");
        _userManager.Setup(manager => manager.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _userManager.Setup(manager => manager.GetUserIdAsync(user)).ReturnsAsync(user.Id.ToString());
        _userManager.Setup(manager => manager.GetUserNameAsync(user)).ReturnsAsync("bob");
        _userManager.Setup(manager => manager.GetEmailAsync(user)).ReturnsAsync(string.Empty);
        _signInManager.Setup(manager => manager.CreateUserPrincipalAsync(user))
            .ReturnsAsync(() => new ClaimsPrincipal(new ClaimsIdentity("TestAuth")));
        var controller = CreateController(FrontendBaseUrl);

        var result = Assert.IsType<SignInResult>(await controller.Authorize());

        Assert.Empty(result.Principal.GetResources());
        Assert.Null(result.Principal.FindFirst(OpenIddictConstants.Claims.Email));
        Assert.Equal("bob", result.Principal.GetClaim(OpenIddictConstants.Claims.Name));
        AssertDestinations(result.Principal, OpenIddictConstants.Claims.Subject, expectedCount: 2);
        AssertDestinations(result.Principal, OpenIddictConstants.Claims.Name, expectedCount: 0);
    }

    [Fact]
    public async Task Authorize_WithCrmApiScopeButWithoutProfileOrEmailScopes_LimitsNameAndEmailDestinations()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "carol", Email = "carol@example.test", FirstName = "Carol", LastName = "Test" };
        SetUser(user, authenticated: true);
        SetOpenIddictRequestScope("crm_api");
        _userManager.Setup(manager => manager.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _userManager.Setup(manager => manager.GetUserIdAsync(user)).ReturnsAsync(user.Id.ToString());
        _userManager.Setup(manager => manager.GetUserNameAsync(user)).ReturnsAsync("carol");
        _userManager.Setup(manager => manager.GetEmailAsync(user)).ReturnsAsync("carol@example.test");
        _signInManager.Setup(manager => manager.CreateUserPrincipalAsync(user))
            .ReturnsAsync(() => new ClaimsPrincipal(new ClaimsIdentity("TestAuth")));
        var controller = CreateController(FrontendBaseUrl);

        var result = Assert.IsType<SignInResult>(await controller.Authorize());

        Assert.Contains("crm_api", result.Principal.GetResources());
        Assert.Equal("carol@example.test", result.Principal.GetClaim(OpenIddictConstants.Claims.Email));
        AssertDestinations(result.Principal, OpenIddictConstants.Claims.Name, expectedCount: 0);
        AssertDestinations(result.Principal, OpenIddictConstants.Claims.Email, expectedCount: 0);
        AssertDestinations(result.Principal, OpenIddictConstants.Claims.Subject, expectedCount: 2);
    }

    [Fact]
    public void Logout_WithoutOpenIddictServerRequest_ThrowsInvalidOperationException()
    {
        _httpContext.Features.Set(new OpenIddictServerAspNetCoreFeature());
        var controller = CreateController(FrontendBaseUrl);

        var exception = Assert.Throws<InvalidOperationException>(() => controller.Logout());

        Assert.Equal("The OpenID Connect request cannot be retrieved.", exception.Message);
    }

    [Fact]
    public void Logout_RedirectsToFrontendLogoutWithReturnUrl()
    {
        _httpContext.Request.Path = "/connect/logout";
        _httpContext.Request.QueryString = new QueryString("?client_id=crm-client");
        var controller = CreateController(FrontendBaseUrl);

        var result = Assert.IsType<RedirectResult>(controller.Logout());

        Assert.StartsWith("https://frontend.example.test/logout?returnUrl=", result.Url);
        var encoded = result.Url![(result.Url.IndexOf("returnUrl=", StringComparison.Ordinal) + "returnUrl=".Length)..];
        Assert.Equal("/connect/logout?client_id=crm-client", Uri.UnescapeDataString(encoded));
    }

    [Theory]
    [InlineData("http://localhost:5173")]
    [InlineData("https://frontend.example.test/")]
    public void Logout_SupportsHttpAndHttpsBaseUrls(string baseUrl)
    {
        var controller = CreateController(baseUrl);

        var result = Assert.IsType<RedirectResult>(controller.Logout());

        Assert.StartsWith($"{baseUrl.TrimEnd('/')}/logout?returnUrl=", result.Url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-url")]
    [InlineData("ftp://frontend.example.test")]
    public void Logout_RejectsInvalidFrontendBaseUrl(string? baseUrl)
    {
        var controller = CreateController(baseUrl);

        var exception = Assert.Throws<InvalidOperationException>(() => controller.Logout());

        Assert.Equal("Frontend:BaseUrl must be a valid HTTP or HTTPS URL.", exception.Message);
    }

    [Fact]
    public async Task LogoutPost_WithoutOpenIddictServerRequest_ThrowsBeforeSigningOut()
    {
        _httpContext.Features.Set(new OpenIddictServerAspNetCoreFeature());
        var controller = CreateController(FrontendBaseUrl);

        await Assert.ThrowsAsync<InvalidOperationException>(() => controller.LogoutPost());

        _signInManager.Verify(manager => manager.SignOutAsync(), Times.Never);
    }

    [Fact]
    public async Task LogoutPost_SignsOutIdentityAndReturnsOpenIddictSignOut()
    {
        _signInManager.Setup(manager => manager.SignOutAsync()).Returns(Task.CompletedTask);
        var controller = CreateController(FrontendBaseUrl);

        var result = await controller.LogoutPost();

        var signOut = Assert.IsType<SignOutResult>(result);
        Assert.Equal(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, Assert.Single(signOut.AuthenticationSchemes));
        _signInManager.Verify(manager => manager.SignOutAsync(), Times.Once);
    }

    private AuthorizationController CreateController(string? baseUrl)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Frontend:BaseUrl"] = baseUrl })
            .Build();
        return new AuthorizationController(configuration, _signInManager.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = _httpContext }
        };
    }

    private void SetUser(ApplicationUser? user, bool authenticated)
    {
        var claims = user is not null ? new[] { new Claim("sub", user.Id.ToString()) } : Array.Empty<Claim>();
        _httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticated ? "TestAuth" : null));
    }

    private void SetOpenIddictRequestScope(string scope) =>
        _httpContext.GetOpenIddictServerRequest()!.Scope = scope;

    private static void AssertDestinations(ClaimsPrincipal principal, string claimType, int expectedCount)
    {
        var claim = Assert.Single(principal.Claims, claim => claim.Type == claimType);
        var destinations = claim.GetDestinations();
        Assert.Equal(expectedCount, destinations.Length);
        if (expectedCount == 2)
        {
            Assert.Contains(OpenIddictConstants.Destinations.AccessToken, destinations);
            Assert.Contains(OpenIddictConstants.Destinations.IdentityToken, destinations);
        }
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
        Mock.Of<ILogger<UserManager<ApplicationUser>>>());

    private static Mock<SignInManager<ApplicationUser>> CreateSignInManager(UserManager<ApplicationUser> userManager) => new(
        userManager,
        Mock.Of<IHttpContextAccessor>(),
        Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(),
        Options.Create(new IdentityOptions()),
        Mock.Of<ILogger<SignInManager<ApplicationUser>>>(),
        Mock.Of<IAuthenticationSchemeProvider>(),
        Mock.Of<IUserConfirmation<ApplicationUser>>());
}
