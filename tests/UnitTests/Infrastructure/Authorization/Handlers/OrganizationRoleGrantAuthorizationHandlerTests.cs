using System.Security.Claims;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Authorization.Handlers;
using Infrastructure.Authorization.Policies;
using Infrastructure.Authorization.Requirements;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace UnitTests.Infrastructure.Authorization.Handlers;

public sealed class OrganizationRoleGrantAuthorizationHandlerTests
{
    [Theory]
    [InlineData(OrganizationRoleTypeEnum.Owner, OrganizationRoleTypeEnum.Owner, true)]
    [InlineData(OrganizationRoleTypeEnum.Owner, OrganizationRoleTypeEnum.Viewer, true)]
    [InlineData(OrganizationRoleTypeEnum.Admin, OrganizationRoleTypeEnum.Manager, true)]
    [InlineData(OrganizationRoleTypeEnum.Admin, OrganizationRoleTypeEnum.Sales, true)]
    [InlineData(OrganizationRoleTypeEnum.Admin, OrganizationRoleTypeEnum.Viewer, true)]
    [InlineData(OrganizationRoleTypeEnum.Admin, OrganizationRoleTypeEnum.Owner, false)]
    [InlineData(OrganizationRoleTypeEnum.Admin, OrganizationRoleTypeEnum.Admin, false)]
    [InlineData(OrganizationRoleTypeEnum.Manager, OrganizationRoleTypeEnum.Sales, true)]
    [InlineData(OrganizationRoleTypeEnum.Manager, OrganizationRoleTypeEnum.Viewer, true)]
    [InlineData(OrganizationRoleTypeEnum.Manager, OrganizationRoleTypeEnum.Manager, false)]
    [InlineData(OrganizationRoleTypeEnum.Manager, OrganizationRoleTypeEnum.Admin, false)]
    [InlineData(OrganizationRoleTypeEnum.Sales, OrganizationRoleTypeEnum.Viewer, false)]
    [InlineData(OrganizationRoleTypeEnum.Viewer, OrganizationRoleTypeEnum.Viewer, false)]
    public async Task HandleAsync_EvaluatesRoleHierarchy(
        OrganizationRoleTypeEnum grantorRole,
        OrganizationRoleTypeEnum requestedRole,
        bool expected)
    {
        var userId = Guid.NewGuid();
        var organization = new Organization("Acme", "DOC-1", null);
        using var db = CreateContext();
        await SeedRolesAsync(db);
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(new OrganizationMember(organization.Id, userId, grantorRole, DateTime.UtcNow));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var httpContext = CreateHttpContext(
            userId,
            organization.Id.ToString(),
            requestedRole.ToString());
        var (authContext, handler) = CreateHandlerContext(db, httpContext);

        await handler.HandleAsync(authContext);

        Assert.Equal(expected, authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_AcceptsNumericEnumRouteValueAndNameIdentifierFallback()
    {
        var userId = Guid.NewGuid();
        var organization = new Organization("Acme", "DOC-1", null);
        using var db = CreateContext();
        await SeedRolesAsync(db);
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(new OrganizationMember(organization.Id, userId, OrganizationRoleTypeEnum.Admin, DateTime.UtcNow));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var httpContext = CreateHttpContext(
            userId: null,
            organizationId: organization.Id.ToString(),
            roleId: ((int)OrganizationRoleTypeEnum.Viewer).ToString());
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test"));
        var (authContext, handler) = CreateHandlerContext(db, httpContext, httpContext.User);

        await handler.HandleAsync(authContext);

        Assert.True(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenHttpContextIsNull()
    {
        using var db = CreateContext();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString())], "test"));
        var (authContext, handler) = CreateHandlerContext(db, httpContext: null, user);

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenUserHasNoIdentity()
    {
        using var db = CreateContext();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal()
        };
        httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationIdRouteValue] = Guid.NewGuid().ToString();
        httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationRoleIdRouteValue] = "Viewer";
        var (authContext, handler) = CreateHandlerContext(db, httpContext, httpContext.User);

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenUserIsUnauthenticated()
    {
        using var db = CreateContext();
        var httpContext = CreateHttpContext(Guid.NewGuid(), Guid.NewGuid().ToString(), "Viewer");
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
        var (authContext, handler) = CreateHandlerContext(db, httpContext);

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenSubjectAndNameIdentifierAreMissing()
    {
        using var db = CreateContext();
        var httpContext = CreateHttpContext(null, Guid.NewGuid().ToString(), "Viewer");
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity([], "test"));
        var (authContext, handler) = CreateHandlerContext(db, httpContext, httpContext.User);

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenSubjectClaimIsInvalidEvenIfNameIdentifierIsValid()
    {
        var userId = Guid.NewGuid();
        using var db = CreateContext();
        var httpContext = CreateHttpContext(userId, Guid.NewGuid().ToString(), "Viewer");
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("sub", "not-a-guid"),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString())
            ], "test"));
        httpContext.User = principal;
        var (authContext, handler) = CreateHandlerContext(db, httpContext, principal);

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Theory]
    [InlineData(null, "Viewer")]
    [InlineData("not-a-guid", "Viewer")]
    [InlineData("OrgId", null)]
    [InlineData("OrgId", "not-a-role")]
    public async Task HandleAsync_DoesNotSucceedWhenRouteValuesAreInvalid(string? organizationIdRoute, string? roleRoute)
    {
        var userId = Guid.NewGuid();
        using var db = CreateContext();
        var httpContext = CreateHttpContext(userId, organizationIdRoute, roleRoute);
        var (authContext, handler) = CreateHandlerContext(db, httpContext);

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenMemberIsSuspended()
    {
        var userId = Guid.NewGuid();
        var organization = new Organization("Acme", "DOC-1", null);
        var member = new OrganizationMember(organization.Id, userId, OrganizationRoleTypeEnum.Owner, DateTime.UtcNow);
        member.Suspend();
        using var db = CreateContext();
        await SeedRolesAsync(db);
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var (authContext, handler) = CreateHandlerContext(
            db, CreateHttpContext(userId, organization.Id.ToString(), "Sales"));

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenOrganizationIsSuspended()
    {
        var userId = Guid.NewGuid();
        var organization = new Organization("Acme", "DOC-1", null);
        organization.Suspend();
        using var db = CreateContext();
        await SeedRolesAsync(db);
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(new OrganizationMember(organization.Id, userId, OrganizationRoleTypeEnum.Owner, DateTime.UtcNow));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var (authContext, handler) = CreateHandlerContext(
            db, CreateHttpContext(userId, organization.Id.ToString(), "Sales"));

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenGrantorOrganizationRoleIsInactive()
    {
        var userId = Guid.NewGuid();
        var organization = new Organization("Acme", "DOC-1", null);
        using var db = CreateContext();
        db.OrganizationRoles.Add(CreateRole(OrganizationRoleTypeEnum.Owner, OrganizationRoleCodes.Owner, isActive: false));
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(new OrganizationMember(organization.Id, userId, OrganizationRoleTypeEnum.Owner, DateTime.UtcNow));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var (authContext, handler) = CreateHandlerContext(
            db, CreateHttpContext(userId, organization.Id.ToString(), "Sales"));
        db.OrganizationRoles.Add(CreateRole(OrganizationRoleTypeEnum.Sales, OrganizationRoleCodes.Sales, isActive: true));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenRequestedRoleIsMissingOrInactive()
    {
        var userId = Guid.NewGuid();
        var organization = new Organization("Acme", "DOC-1", null);
        using var db = CreateContext();
        db.OrganizationRoles.Add(CreateRole(OrganizationRoleTypeEnum.Owner, OrganizationRoleCodes.Owner, isActive: true));
        db.OrganizationRoles.Add(CreateRole(OrganizationRoleTypeEnum.Sales, OrganizationRoleCodes.Sales, isActive: false));
        db.Organizations.Add(organization);
        db.OrganizationMembers.Add(new OrganizationMember(organization.Id, userId, OrganizationRoleTypeEnum.Owner, DateTime.UtcNow));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        // Sales exists in the OrganizationRole enum, but only inactive in the database.
        var inactiveContext = CreateHandlerContext(db, CreateHttpContext(userId, organization.Id.ToString(), "Sales"));
        await inactiveContext.handler.HandleAsync(inactiveContext.authContext);
        Assert.False(inactiveContext.authContext.HasSucceeded);

        // Manager is not seeded in OrganizationRoles at all.
        var missingContext = CreateHandlerContext(db, CreateHttpContext(userId, organization.Id.ToString(), "Manager"));
        await missingContext.handler.HandleAsync(missingContext.authContext);
        Assert.False(missingContext.authContext.HasSucceeded);

        // Numeric enum value that is not defined on OrganizationRoleTypeEnum.
        var undefinedContext = CreateHandlerContext(db, CreateHttpContext(userId, organization.Id.ToString(), "999"));
        await undefinedContext.handler.HandleAsync(undefinedContext.authContext);
        Assert.False(undefinedContext.authContext.HasSucceeded);
    }

    [Fact]
    public async Task HandleAsync_DoesNotSucceedWhenMembershipBelongsToAnotherOrganization()
    {
        var userId = Guid.NewGuid();
        var memberOrg = new Organization("Acme", "DOC-1", null);
        var otherOrg = new Organization("Other", "DOC-2", null);
        using var db = CreateContext();
        await SeedRolesAsync(db);
        db.Organizations.AddRange(memberOrg, otherOrg);
        db.OrganizationMembers.Add(new OrganizationMember(memberOrg.Id, userId, OrganizationRoleTypeEnum.Owner, DateTime.UtcNow));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var (authContext, handler) = CreateHandlerContext(
            db, CreateHttpContext(userId, otherOrg.Id.ToString(), "Sales"));

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    private static ApplicationDbContext CreateContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    private static async Task SeedRolesAsync(ApplicationDbContext db)
    {
        db.OrganizationRoles.AddRange(
            CreateRole(OrganizationRoleTypeEnum.Owner, OrganizationRoleCodes.Owner, true),
            CreateRole(OrganizationRoleTypeEnum.Admin, OrganizationRoleCodes.Admin, true),
            CreateRole(OrganizationRoleTypeEnum.Manager, OrganizationRoleCodes.Manager, true),
            CreateRole(OrganizationRoleTypeEnum.Sales, OrganizationRoleCodes.Sales, true),
            CreateRole(OrganizationRoleTypeEnum.Viewer, OrganizationRoleCodes.Viewer, true));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static DefaultHttpContext CreateHttpContext(Guid? userId, string? organizationId, string? roleId)
    {
        var context = new DefaultHttpContext();
        var claims = userId.HasValue ? new[] { new Claim("sub", userId.Value.ToString()) } : Array.Empty<Claim>();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        context.Request.RouteValues[OrganizationRolePolicies.OrganizationIdRouteValue] = organizationId;
        context.Request.RouteValues[OrganizationRolePolicies.OrganizationRoleIdRouteValue] = roleId;
        return context;
    }

    private static (AuthorizationHandlerContext authContext, OrganizationRoleGrantAuthorizationHandler handler)
        CreateHandlerContext(ApplicationDbContext db, DefaultHttpContext? httpContext, ClaimsPrincipal? user = null)
    {
        var principal = user ?? httpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());
        var requirement = new OrganizationRoleGrantRequirement();
        var authContext = new AuthorizationHandlerContext([requirement], principal, null);
        var handler = new OrganizationRoleGrantAuthorizationHandler(
            db,
            new HttpContextAccessor { HttpContext = httpContext });
        return (authContext, handler);
    }

    private static OrganizationRole CreateRole(OrganizationRoleTypeEnum id, string code, bool isActive)
    {
        var role = (OrganizationRole)Activator.CreateInstance(typeof(OrganizationRole), nonPublic: true)!;
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Id))!.SetValue(role, id);
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Code))!.SetValue(role, code);
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Name))!.SetValue(role, code);
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.Description))!.SetValue(role, code);
        typeof(OrganizationRole).GetProperty(nameof(OrganizationRole.IsActive))!.SetValue(role, isActive);
        return role;
    }
}
