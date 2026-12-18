using Domain.Entities;
using Task = System.Threading.Tasks.Task;

namespace Application.Interfaces;

public interface IOrganizationMemberRepository
{
    Task<OrganizationMember?> GetByOrganizationAndUserAsync(
        Guid organizationId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<bool> TryAddAsync(OrganizationMember member, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
