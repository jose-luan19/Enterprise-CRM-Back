using System.Security.Claims;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Authorization.Handlers;
using Infrastructure.Authorization.Requirements;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace UnitTests.Infrastructure.Authorization.Handlers;

public sealed class OrganizationRoleAuthorizationHandlerTests
{
    [Fact]
    public async Task HandleAsync_SucceedsForActiveMemberWithAllowedRole()
    {
        var userId = Guid.NewGuid();
        var organization = new Organization("Northwind", "DOC-1", null);
        using var db = CreateContext();
        db.Organizations.Add(organization);
        db.OrganizationRoles.Add(CreateRole(OrganizationRoleTypeEnum.Owner, "OWNER", true));
        db.OrganizationMembers.Add(new OrganizationMember(organization.Id, userId, OrganizationRoleTypeEnum.Owner, DateTime.UtcNow));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var httpContext = CreateHttpContext(userId, organization.Id.ToString());
        var requirement = new OrganizationRoleRequirement("OWNER", "ADMIN");
        var authorizationContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);
        var handler = new OrganizationRoleAuthorizationHandler(db, new HttpContextAccessor { HttpContext = httpContext });

        await handler.HandleAsync(authorizationContext);

        Assert.True(authorizationContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenUserIsUnauthenticated()
    {
        using var db = CreateContext();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.RouteValues["organizationId"] = Guid.NewGuid().ToString();
        var requirement = new OrganizationRoleRequirement("OWNER");
        var authorizationContext = new AuthorizationHandlerContext(
            [requirement],
            new ClaimsPrincipal(new ClaimsIdentity()),
            null);
        var handler = new OrganizationRoleAuthorizationHandler(db, new HttpContextAccessor { HttpContext = httpContext });

        await handler.HandleAsync(authorizationContext);

        Assert.False(authorizationContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenOrganizationMemberIsSuspended()
    {
        var userId = Guid.NewGuid();
        var organization = new Organization("Northwind", "DOC-1", null);
        var member = new OrganizationMember(organization.Id, userId, OrganizationRoleTypeEnum.Owner, DateTime.UtcNow);
        member.Suspend();
        using var db = CreateContext();
        db.Organizations.Add(organization);
        db.OrganizationRoles.Add(CreateRole(OrganizationRoleTypeEnum.Owner, "OWNER", true));
        db.OrganizationMembers.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var httpContext = CreateHttpContext(userId, organization.Id.ToString());
        var requirement = new OrganizationRoleRequirement("OWNER");
        var authorizationContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);
        var handler = new OrganizationRoleAuthorizationHandler(db, new HttpContextAccessor { HttpContext = httpContext });

        await handler.HandleAsync(authorizationContext);

        Assert.False(authorizationContext.HasSucceeded);
    }

    private static ApplicationDbContext CreateContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static DefaultHttpContext CreateHttpContext(Guid userId, string organizationId)
    {
        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", userId.ToString())], "test"));
        context.Request.RouteValues["organizationId"] = organizationId;
        return context;
    }

    private static OrganizationRole CreateRole(OrganizationRoleTypeEnum id, string code, bool active)
    {
        var role = (OrganizationRole)Activator.CreateInstance(typeof(OrganizationRole), nonPublic: true)!;
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Id))!.SetValue(role, id);
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Code))!.SetValue(role, code);
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Name))!.SetValue(role, code);
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Description))!.SetValue(role, code);
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.IsActive))!.SetValue(role, active);
        return role;
    }
}
