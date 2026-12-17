using Domain.Entities;
using Task = System.Threading.Tasks.Task;

namespace Application.Interfaces;

public interface IOrganizationMemberRepository
{
    Task<OrganizationMember?> GetByOrganizationAndUserAsync(
        Guid organizationId,
        Guid userId,
        CancellationToken cancellationToken);

    void Add(OrganizationMember member);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
