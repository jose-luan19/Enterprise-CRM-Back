using System.Linq.Expressions;
using Application.Common.Models;

namespace Application.Interfaces.Repositories;

public interface IBaseRepository<TEntity>
    where TEntity : class
{
    Task<TEntity?> GetByIdAsync<TKey>(
        TKey id,
        Expression<Func<TEntity, TKey>> keySelector,
        CancellationToken cancellationToken = default);

    Task<TEntity?> GetByFieldAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TEntity>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TEntity>> GetAllFilteredAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<PagedResult<TEntity>> GetPaginatedAsync(
        PaginationParams pagination,
        Expression<Func<TEntity, object>> orderBy,
        Expression<Func<TEntity, object>>? thenOrderBy = null,
        Expression<Func<TEntity, bool>>? filter = null,
        bool descending = false,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        TEntity entity,
        CancellationToken cancellationToken = default);

    void Update(TEntity entity);

    void Delete(TEntity entity);
}
