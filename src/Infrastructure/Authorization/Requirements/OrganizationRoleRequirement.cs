using Microsoft.AspNetCore.Authorization;

namespace Infrastructure.Authorization.Requirements;

public sealed class OrganizationRoleRequirement : IAuthorizationRequirement
{
    public OrganizationRoleRequirement(params string[] allowedRoleCodes)
    {
        AllowedRoleCodes = allowedRoleCodes;
    }

    public IReadOnlyCollection<string> AllowedRoleCodes { get; }
}
