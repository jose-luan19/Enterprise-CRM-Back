using System.Security.Claims;
using Domain.Enums;
using Infrastructure.Identity.Services.HttpContext;
using Microsoft.AspNetCore.Http;

namespace IntegrationTests.Infrastructure.Identity.Services.HttpContext;

public sealed class HttpContextCurrentActorServiceTests
{
    [Fact]
    public void HttpActorService_RequiresIdentity_AndSupportsExplicitSystemScope()
    {
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        };
        var actorService = new HttpContextCurrentActorService(accessor);

        Assert.Throws<InvalidOperationException>(() => actorService.GetRequiredActor());

        using (actorService.UseSystemActor())
        {
            Assert.Equal(AuditActorTypesEnum.System, actorService.GetRequiredActor().Type);
            Assert.Null(actorService.GetRequiredActor().UserId);
        }

        var userId = Guid.NewGuid();
        accessor.HttpContext!.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", userId.ToString())], "test-authentication"));

        var userActor = actorService.GetRequiredActor();
        Assert.Equal(AuditActorTypesEnum.User, userActor.Type);
        Assert.Equal(userId, userActor.UserId);
    }
}
