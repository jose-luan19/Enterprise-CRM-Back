using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace Infrastructure.Persistence.Repositories;

public sealed class OrganizationMemberRepository : IOrganizationMemberRepository
{
    private readonly ApplicationDbContext _context;

    public OrganizationMemberRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<OrganizationMember?> GetByOrganizationAndUserAsync(
        Guid organizationId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return _context.OrganizationMembers.SingleOrDefaultAsync(
            member => member.OrganizationId == organizationId && member.UserId == userId,
            cancellationToken);
    }

    public async Task<bool> TryAddAsync(
        OrganizationMember member,
        CancellationToken cancellationToken)
    {
        _context.OrganizationMembers.Add(member);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception, member))
        {
            _context.Entry(member).State = EntityState.Detached;
            return false;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }

    private static bool IsUniqueConstraintViolation(
        DbUpdateException exception,
        OrganizationMember member) =>
        exception.Entries.Any(entry => ReferenceEquals(entry.Entity, member)) &&
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
