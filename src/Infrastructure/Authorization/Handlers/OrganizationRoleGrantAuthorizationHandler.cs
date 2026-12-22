using System.Security.Claims;
using Domain.Enums;
using Infrastructure.Authorization.Policies;
using Infrastructure.Authorization.Requirements;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Authorization.Handlers;

public sealed class OrganizationRoleGrantAuthorizationHandler
    : AuthorizationHandler<OrganizationRoleGrantRequirement>
{
    private readonly ApplicationDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public OrganizationRoleGrantAuthorizationHandler(
        ApplicationDbContext context,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OrganizationRoleGrantRequirement requirement)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext?.User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(context.User.FindFirstValue("sub") ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !Guid.TryParse(Convert.ToString(
                httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationIdRouteValue]), out var organizationId) ||
            !Enum.TryParse<OrganizationRoleTypeEnum>(Convert.ToString(
                httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationRoleIdRouteValue]),
                out var organizationRoleId))
        {
            return;
        }

        var grantorRoleCode = await _context.OrganizationMembers
            .AsNoTracking()
            .Where(member => member.OrganizationId == organizationId &&
                             member.UserId == userId &&
                             member.Status == MembershipStatusEnum.Active &&
                             member.Organization.Status == OrganizationStatusEnum.Active &&
                             member.OrganizationRole.IsActive)
            .Select(member => member.OrganizationRole.Code)
            .SingleOrDefaultAsync();
        if (grantorRoleCode is null)
        {
            return;
        }

        var requestedRoleCode = await _context.OrganizationRoles
            .AsNoTracking()
            .Where(role => role.Id == organizationRoleId && role.IsActive)
            .Select(role => role.Code)
            .SingleOrDefaultAsync();
        if (requestedRoleCode is not null &&
            OrganizationRoleGrantPolicy.CanGrant(grantorRoleCode, requestedRoleCode))
        {
            context.Succeed(requirement);
        }
    }
}
