using System.Net;
using System.Security.Claims;
using Infrastructure.Identity.Services.Authentication.External;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace UnitTests.Infrastructure.Identity.Services.Authentication.External;

public sealed class ExternalProviderEmailServiceTests
{
    [Theory]
    [InlineData("true", "person@example.test")]
    [InlineData("false", null)]
    [InlineData("not-a-bool", null)]
    public async Task Google_ReturnsEmailOnlyWhenVerified(string verified, string? expected)
    {
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var service = new ExternalProviderEmailService(factory.Object);
        var info = CreateInfo("Google", new[]
        {
            new Claim(ClaimTypes.Email, "person@example.test"),
            new Claim("email_verified", verified)
        });

        var result = await service.GetVerifiedEmailAsync(info, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result);
        factory.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UnsupportedProvider_ReturnsNull()
    {
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var service = new ExternalProviderEmailService(factory.Object);

        var result = await service.GetVerifiedEmailAsync(CreateInfo("Other"), TestContext.Current.CancellationToken);

        Assert.Null(result);
        factory.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GitHubWithoutAccessToken_ReturnsNullWithoutCreatingClient()
    {
        var factory = new Mock<IHttpClientFactory>(MockBehavior.Strict);
        var service = new ExternalProviderEmailService(factory.Object);

        var result = await service.GetVerifiedEmailAsync(CreateInfo("GitHub"), TestContext.Current.CancellationToken);

        Assert.Null(result);
        factory.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GitHub_ReturnsVerifiedPrimaryEmail()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                [
                  { "email": "secondary@example.test", "primary": false, "verified": true },
                  { "email": "unverified@example.test", "primary": true, "verified": false },
                  { "email": "primary@example.test", "primary": true, "verified": true }
                ]
                """)
        });
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient("GitHub"))
            .Returns(new HttpClient(handler) { BaseAddress = new Uri("https://api.github.test/") });
        var service = new ExternalProviderEmailService(factory.Object);

        var result = await service.GetVerifiedEmailAsync(CreateInfo(
            "GitHub",
            tokens: new[] { new AuthenticationToken { Name = "access_token", Value = "test-token" } }), TestContext.Current.CancellationToken);

        Assert.Equal("primary@example.test", result);
        Assert.Equal("Bearer", handler.AuthorizationScheme);
        Assert.Equal("test-token", handler.AuthorizationParameter);
        factory.Verify(x => x.CreateClient("GitHub"), Times.Once);
    }

    [Fact]
    public async Task GitHubHttpFailure_ReturnsNull()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient("GitHub"))
            .Returns(new HttpClient(handler) { BaseAddress = new Uri("https://api.github.test/") });
        var service = new ExternalProviderEmailService(factory.Object);

        var result = await service.GetVerifiedEmailAsync(CreateInfo(
            "GitHub",
            tokens: new[] { new AuthenticationToken { Name = "access_token", Value = "test-token" } }), TestContext.Current.CancellationToken);

        Assert.Null(result);
    }

    private static ExternalLoginInfo CreateInfo(
        string provider,
        IEnumerable<Claim>? claims = null,
        IEnumerable<AuthenticationToken>? tokens = null)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims ?? [], "external"));
        return new ExternalLoginInfo(principal, provider, "provider-user", provider)
        {
            AuthenticationTokens = tokens?.ToList()
        };
    }

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public string? AuthorizationScheme { get; private set; }
        public string? AuthorizationParameter { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            AuthorizationScheme = request.Headers.Authorization?.Scheme;
            AuthorizationParameter = request.Headers.Authorization?.Parameter;
            return Task.FromResult(respond(request));
        }
    }
}
