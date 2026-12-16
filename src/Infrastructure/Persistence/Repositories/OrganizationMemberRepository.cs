using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public sealed class OrganizationMemberRepository : IOrganizationMemberRepository
{
    private readonly ApplicationDbContext _context;

    public OrganizationMemberRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public System.Threading.Tasks.Task<OrganizationMember?> GetByOrganizationAndUserAsync(
        Guid organizationId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return _context.OrganizationMembers.SingleOrDefaultAsync(
            member => member.OrganizationId == organizationId && member.UserId == userId,
            cancellationToken);
    }

    public void Add(OrganizationMember member)
    {
        _context.OrganizationMembers.Add(member);
    }

    public System.Threading.Tasks.Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }
}
