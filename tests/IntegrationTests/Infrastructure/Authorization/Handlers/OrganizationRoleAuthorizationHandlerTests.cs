using System.Security.Claims;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Authorization.Handlers;
using Infrastructure.Authorization.Policies;
using Infrastructure.Authorization.Requirements;
using Infrastructure.Persistence.Context;
using Infrastructure.Identity.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace IntegrationTests.Infrastructure.Authorization.Handlers;

public sealed class OrganizationRoleAuthorizationHandlerTests
{
    [Fact]
    public async Task OrganizationAuthorization_RequiresAnActiveMembershipAndMatchingRole()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken: TestContext.Current.CancellationToken);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync(cancellationToken: TestContext.Current.CancellationToken);

        var organization = new Organization("Example", "EXAMPLE-001", null);
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Example",
            LastName = "User"
        };
        var member = new OrganizationMember(
            organization.Id, user.Id, OrganizationRoleTypeEnum.Viewer, DateTime.UtcNow);
        context.AddRange(organization, user, member);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationIdRouteValue] = organization.Id.ToString();
        httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationRoleIdRouteValue] =
            OrganizationRoleTypeEnum.Sales.ToString();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "Test"));
        var handler = new OrganizationRoleAuthorizationHandler(
            context,
            new HttpContextAccessor { HttpContext = httpContext });
        var requirement = new OrganizationRoleRequirement(OrganizationRoleCodes.Viewer);
        var authorizationContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);

        await handler.HandleAsync(authorizationContext);

        Assert.True(authorizationContext.HasSucceeded);

        member.Suspend();
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var suspendedContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);
        await handler.HandleAsync(suspendedContext);
        Assert.False(suspendedContext.HasSucceeded);
    }
}
