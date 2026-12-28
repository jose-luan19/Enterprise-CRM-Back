using System.Security.Claims;
using Infrastructure.Identity.Services.HttpContext;
using Microsoft.AspNetCore.Http;

namespace UnitTests.Infrastructure.Identity.Services.HttpContext;

public sealed class HttpContextCurrentUserContextTests
{
    [Fact]
    public void UserIdAndEmail_AreNullWhenNoAuthenticatedRequestExists()
    {
        var userContext = CreateUserContext(new DefaultHttpContext());

        Assert.Null(userContext.UserId);
        Assert.Null(userContext.Email);
    }

    [Fact]
    public void UserIdAndEmail_ReadStandardClaims()
    {
        var userId = Guid.NewGuid();
        var userContext = CreateUserContext(CreateContext(
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Email, "person@example.test")));

        Assert.Equal(userId, userContext.UserId);
        Assert.Equal("person@example.test", userContext.Email);
    }

    [Fact]
    public void UserIdAndEmail_FallBackToOidcClaims()
    {
        var userId = Guid.NewGuid();
        var userContext = CreateUserContext(CreateContext(
            new Claim("sub", userId.ToString()),
            new Claim("email", "person@example.test")));

        Assert.Equal(userId, userContext.UserId);
        Assert.Equal("person@example.test", userContext.Email);
    }

    [Theory]
    [InlineData("bad-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void UserId_IsNullForInvalidIdentifier(string value)
    {
        var userContext = CreateUserContext(CreateContext(new Claim("sub", value)));

        Assert.Null(userContext.UserId);
    }

    private static HttpContextCurrentUserContext CreateUserContext(Microsoft.AspNetCore.Http.HttpContext context) =>
        new(new HttpContextAccessor { HttpContext = context });

    private static DefaultHttpContext CreateContext(params Claim[] claims)
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        return context;
    }
}
