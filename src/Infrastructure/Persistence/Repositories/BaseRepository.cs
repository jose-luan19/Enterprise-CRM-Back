using System.Linq.Expressions;
using Application.Common.Models;
using Application.Interfaces.Repositories;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class BaseRepository<TEntity>(
    ApplicationDbContext context)
    : IBaseRepository<TEntity>
    where TEntity : class
{
    protected readonly ApplicationDbContext Context = context;
    protected readonly DbSet<TEntity> DbSet = context.Set<TEntity>();

    public virtual async Task<TEntity?> GetByIdAsync<TKey>(
        TKey id,
        Expression<Func<TEntity, TKey>> keySelector,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keySelector);

        var predicate = Expression.Lambda<Func<TEntity, bool>>(
            Expression.Equal(
                keySelector.Body,
                Expression.Constant(id, typeof(TKey))),
            keySelector.Parameters);

        return await DbSet.FirstOrDefaultAsync(
            predicate,
            cancellationToken);
    }

    public virtual async Task<TEntity?> GetByFieldAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return await DbSet.FirstOrDefaultAsync(
            predicate,
            cancellationToken);
    }

    public virtual async Task<IReadOnlyList<TEntity>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await DbSet.ToListAsync(cancellationToken);
    }

    public virtual async Task<IReadOnlyList<TEntity>> GetAllFilteredAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Where(predicate)
            .ToListAsync(cancellationToken);
    }

    public virtual async Task<PagedResult<TEntity>> GetPaginatedAsync(
        PaginationParams pagination,
        Expression<Func<TEntity, object>> orderBy,
        Expression<Func<TEntity, object>>? thenOrderBy = null,
        Expression<Func<TEntity, bool>>? filter = null,
        bool descending = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pagination);
        ArgumentNullException.ThrowIfNull(orderBy);

        if (pagination.PageNumber < 1)
            throw new ArgumentOutOfRangeException(nameof(pagination.PageNumber));

        if (pagination.PageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pagination.PageSize));

        IQueryable<TEntity> query = DbSet;

        if (filter is not null)
            query = query.Where(filter);

        var totalCount = await query.CountAsync(cancellationToken);

        IOrderedQueryable<TEntity> orderedQuery = descending
            ? query.OrderByDescending(orderBy)
            : query.OrderBy(orderBy);

        if (thenOrderBy is not null)
        {
            orderedQuery = descending
                ? orderedQuery.ThenByDescending(thenOrderBy)
                : orderedQuery.ThenBy(thenOrderBy);
        }

        var items = await orderedQuery
            .Skip((pagination.PageNumber - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TEntity>(
            items,
            pagination.PageNumber,
            pagination.PageSize,
            totalCount);
    }

    public virtual async Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default)
    {
        return await DbSet.AnyAsync(predicate, cancellationToken);
    }

    public virtual async Task AddAsync(
        TEntity entity,
        CancellationToken cancellationToken = default)
    {
        await DbSet.AddAsync(entity, cancellationToken);
    }

    public virtual void Update(TEntity entity)
    {
        DbSet.Update(entity);
    }

    public virtual void Delete(TEntity entity)
    {
        DbSet.Remove(entity);
    }
}
