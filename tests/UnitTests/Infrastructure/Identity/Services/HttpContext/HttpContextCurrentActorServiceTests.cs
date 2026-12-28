using System.Security.Claims;
using Application.Models.User;
using Domain.Enums;
using Infrastructure.Identity.Services.HttpContext;
using Microsoft.AspNetCore.Http;

namespace UnitTests.Infrastructure.Identity.Services.HttpContext;

public sealed class HttpContextCurrentActorServiceTests
{
    [Fact]
    public void GetRequiredActor_ThrowsWhenRequestHasNoAuthenticatedUser()
    {
        var service = CreateService(new DefaultHttpContext());

        Assert.Throws<InvalidOperationException>(() => service.GetRequiredActor());
    }

    [Fact]
    public void GetRequiredActor_ReturnsAuthenticatedUserIdentifier()
    {
        var userId = Guid.NewGuid();
        var service = CreateService(CreateContext(
            new Claim(ClaimTypes.NameIdentifier, userId.ToString())));

        var actor = service.GetRequiredActor();

        Assert.Equal(AuditActorTypesEnum.User, actor.Type);
        Assert.Equal(userId, actor.UserId);
    }

    [Fact]
    public void GetRequiredActor_UsesSubjectWhenNameIdentifierIsMissing()
    {
        var userId = Guid.NewGuid();
        var service = CreateService(CreateContext(new Claim("sub", userId.ToString())));

        Assert.Equal(userId, service.GetRequiredActor().UserId);
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void GetRequiredActor_ThrowsWhenAuthenticatedIdentifierIsInvalid(string value)
    {
        var service = CreateService(CreateContext(new Claim("sub", value)));

        Assert.Throws<InvalidOperationException>(() => service.GetRequiredActor());
    }

    [Fact]
    public void UseSystemActor_SetsSystemAndRestoresPreviousActorWhenDisposed()
    {
        var service = CreateService(new DefaultHttpContext());
        var userId = Guid.NewGuid();
        using (service.UseUserActor(userId))
        {
            using (service.UseSystemActor())
            {
                var systemActor = service.GetRequiredActor();
                Assert.Equal(AuditActorTypesEnum.System, systemActor.Type);
                Assert.Null(systemActor.UserId);
            }

            Assert.Equal(userId, service.GetRequiredActor().UserId);
        }

        Assert.Throws<InvalidOperationException>(() => service.GetRequiredActor());
    }

    [Fact]
    public void UseSystemActor_CanBeDisposedMoreThanOnce()
    {
        var service = CreateService(new DefaultHttpContext());
        var scope = service.UseSystemActor();

        scope.Dispose();
        scope.Dispose();

        Assert.Throws<InvalidOperationException>(() => service.GetRequiredActor());
    }

    private static HttpContextCurrentActorService CreateService(Microsoft.AspNetCore.Http.HttpContext context) =>
        new(new HttpContextAccessor { HttpContext = context });

    private static DefaultHttpContext CreateContext(params Claim[] claims)
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        return context;
    }
}
