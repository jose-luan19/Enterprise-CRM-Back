using Domain.Enums;

namespace Domain.Entities;

public class OrganizationRole
{
    private OrganizationRole()
    {
    }

    public OrganizationRoleTypeEnum Id { get; private set; }
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public bool IsSystem { get; private set; }
    public bool IsActive { get; private set; }
    public int DisplayOrder { get; private set; }
}
