using Domain.Entities;

namespace Application.Interfaces;

public interface IOrganizationMemberRepository
{
    Task<OrganizationMember?> GetByOrganizationAndUserAsync(
        Guid organizationId,
        Guid userId,
        CancellationToken cancellationToken);

    void Add(OrganizationMember member);

    System.Threading.Tasks.Task SaveChangesAsync(CancellationToken cancellationToken);
}
