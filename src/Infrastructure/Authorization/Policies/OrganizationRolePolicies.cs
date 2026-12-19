using Domain.Constants;
using Infrastructure.Authorization.Requirements;
using Microsoft.AspNetCore.Authorization;

namespace Infrastructure.Authorization.Policies;

public static class OrganizationRolePolicies
{
    public const string Owner = "Organization.Owner";
    public const string Admin = "Organization.Admin";
    public const string Manager = "Organization.Manager";
    public const string Sales = "Organization.Sales";
    public const string Viewer = "Organization.Viewer";
    public const string InviteMember = "Organization.InviteMember";
    public const string OrganizationIdRouteValue = "organizationId";
    public const string OrganizationRoleIdRouteValue = "organizationRoleId";
    public const string PlatformAdmin = "Platform.Admin";

    public static void Configure(AuthorizationOptions options)
    {
        options.AddPolicy(Owner, policy => policy.Requirements.Add(
            new OrganizationRoleRequirement(OrganizationRoleCodes.Owner)));
        options.AddPolicy(Admin, policy => policy.Requirements.Add(
            new OrganizationRoleRequirement(OrganizationRoleCodes.Owner, OrganizationRoleCodes.Admin)));
        options.AddPolicy(Manager, policy => policy.Requirements.Add(
            new OrganizationRoleRequirement(OrganizationRoleCodes.Owner, OrganizationRoleCodes.Admin,
                OrganizationRoleCodes.Manager)));
        options.AddPolicy(Sales, policy => policy.Requirements.Add(
            new OrganizationRoleRequirement(OrganizationRoleCodes.Owner, OrganizationRoleCodes.Admin,
                OrganizationRoleCodes.Manager, OrganizationRoleCodes.Sales)));
        options.AddPolicy(Viewer, policy => policy.Requirements.Add(
            new OrganizationRoleRequirement(OrganizationRoleCodes.Owner, OrganizationRoleCodes.Admin,
                OrganizationRoleCodes.Manager, OrganizationRoleCodes.Sales, OrganizationRoleCodes.Viewer)));
        options.AddPolicy(InviteMember, policy => policy.Requirements.Add(
            new OrganizationRoleGrantRequirement()));
        options.AddPolicy(PlatformAdmin, policy =>
            policy.RequireRole("PlatformAdmin"));

        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();
    }
}
