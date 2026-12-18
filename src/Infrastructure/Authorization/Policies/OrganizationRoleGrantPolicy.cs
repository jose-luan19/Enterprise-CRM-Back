using Domain.Constants;

namespace Infrastructure.Authorization.Policies;

public static class OrganizationRoleGrantPolicy
{
    public static bool CanGrant(string grantorRoleCode, string requestedRoleCode) =>
        grantorRoleCode switch
        {
            OrganizationRoleCodes.Owner => true,
            OrganizationRoleCodes.Admin => requestedRoleCode is
                OrganizationRoleCodes.Manager or OrganizationRoleCodes.Sales or OrganizationRoleCodes.Viewer,
            OrganizationRoleCodes.Manager => requestedRoleCode is
                OrganizationRoleCodes.Sales or OrganizationRoleCodes.Viewer,
            _ => false
        };
}
