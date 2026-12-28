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

public sealed class OrganizationRoleGrantAuthorizationHandlerTests
{
    [Fact]
    public async Task OrganizationRoleGrantHandler_RequiresActiveMembershipActiveRolesAndAllowedHierarchy()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken: TestContext.Current.CancellationToken);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync(cancellationToken: TestContext.Current.CancellationToken);

        var organization = new Organization("Example", "EXAMPLE-GRANT", null);
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Admin",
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
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var handler = new OrganizationRoleGrantAuthorizationHandler(context, accessor);
        var requirement = new OrganizationRoleGrantRequirement();

        // Viewer cannot grant Sales.
        var viewerContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);
        await handler.HandleAsync(viewerContext);
        Assert.False(viewerContext.HasSucceeded);

        // Admin can grant Sales.
        member.ChangeRole(OrganizationRoleTypeEnum.Admin);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var adminContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);
        await handler.HandleAsync(adminContext);
        Assert.True(adminContext.HasSucceeded);

        // Admin cannot grant Owner.
        httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationRoleIdRouteValue] = "Owner";
        var adminToOwnerContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);
        await handler.HandleAsync(adminToOwnerContext);
        Assert.False(adminToOwnerContext.HasSucceeded);

        // Suspended member loses the grant even when requesting an allowed role.
        httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationRoleIdRouteValue] =
            OrganizationRoleTypeEnum.Sales.ToString();
        member.Suspend();
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var suspendedContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);
        await handler.HandleAsync(suspendedContext);
        Assert.False(suspendedContext.HasSucceeded);
    }
}
