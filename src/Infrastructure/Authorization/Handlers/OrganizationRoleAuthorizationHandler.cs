using System.Security.Claims;
using Infrastructure.Authorization.Policies;
using Infrastructure.Authorization.Requirements;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Authorization.Handlers;

public sealed class OrganizationRoleAuthorizationHandler
    : AuthorizationHandler<OrganizationRoleRequirement>
{
    private readonly ApplicationDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public OrganizationRoleAuthorizationHandler(
        ApplicationDbContext context,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OrganizationRoleRequirement requirement)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext?.User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(context.User.FindFirstValue("sub") ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !Guid.TryParse(Convert.ToString(
                httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationIdRouteValue]), out var organizationId))
        {
            return;
        }

        var isAuthorized = await _context.OrganizationMembers
            .AsNoTracking()
            .Where(member => member.OrganizationId == organizationId &&
                             member.UserId == userId &&
                             member.Status == Domain.Enums.MembershipStatusEnum.Active &&
                             member.Organization.Status == Domain.Enums.OrganizationStatusEnum.Active &&
                             member.OrganizationRole.IsActive &&
                             requirement.AllowedRoleCodes.Contains(member.OrganizationRole.Code))
            .AnyAsync();

        if (isAuthorized)
        {
            context.Succeed(requirement);
        }
    }
}
