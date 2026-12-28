using Domain.Entities;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;
using PaginationParams = Application.Common.Models.PaginationParams;

namespace UnitTests.Infrastructure.Persistence.Repositories;

public sealed class BaseRepositoryTests : IDisposable
{
    private readonly ApplicationDbContext _context = new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task GetByIdAsync_ReturnsEntityMatchingSelectedKey()
    {
        var expected = new Organization("Northwind", "DOC-1", null);
        _context.Organizations.Add(expected);
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var repository = new BaseRepository<Organization>(_context);

        var result = await repository.GetByIdAsync(expected.Id, organization => organization.Id, TestContext.Current.CancellationToken);

        Assert.Same(expected, result);
    }

    [Fact]
    public async Task GetByIdAsync_RejectsNullKeySelector()
    {
        var repository = new BaseRepository<Organization>(_context);

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            repository.GetByIdAsync(Guid.NewGuid(), null!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetByFieldAndFiltered_ReturnMatchingEntities()
    {
        var expected = new Organization("Northwind", "DOC-1", null);
        _context.Organizations.AddRange(expected, new Organization("Contoso", "DOC-2", null));
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var repository = new BaseRepository<Organization>(_context);

        var byField = await repository.GetByFieldAsync(x => x.Document == "DOC-1", TestContext.Current.CancellationToken);
        var filtered = await repository.GetAllFilteredAsync(x => x.Document.StartsWith("DOC-"), TestContext.Current.CancellationToken);

        Assert.Same(expected, byField);
        Assert.Equal(2, filtered.Count);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllEntities()
    {
        _context.Organizations.AddRange(
            new Organization("Northwind", "DOC-1", null),
            new Organization("Contoso", "DOC-2", null));
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var repository = new BaseRepository<Organization>(_context);

        var result = await repository.GetAllAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetPaginatedAsync_AppliesFilterOrderingAndPage()
    {
        _context.Organizations.AddRange(
            new Organization("Bravo", "DOC-3", null),
            new Organization("Alpha", "DOC-2", null),
            new Organization("Charlie", "OTHER", null));
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var repository = new BaseRepository<Organization>(_context);

        var result = await repository.GetPaginatedAsync(
            new PaginationParams { PageNumber = 1, PageSize = 1 },
            organization => organization.Name,
            organization => organization.Document,
            organization => organization.Document.StartsWith("DOC-"),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2, result.TotalCount);
        Assert.Single(result.Items);
        Assert.Equal("Alpha", result.Items[0].Name);
    }

    [Fact]
    public async Task GetPaginatedAsync_SupportsDescendingOrdering()
    {
        _context.Organizations.AddRange(
            new Organization("Alpha", "DOC-1", null),
            new Organization("Charlie", "DOC-2", null));
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
        var repository = new BaseRepository<Organization>(_context);

        var result = await repository.GetPaginatedAsync(
            new PaginationParams { PageNumber = 1, PageSize = 2 },
            organization => organization.Name,
            descending: true,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("Charlie", result.Items[0].Name);
        Assert.Equal("Alpha", result.Items[1].Name);
    }

    [Fact]
    public async Task GetPaginatedAsync_RejectsInvalidArguments()
    {
        var repository = new BaseRepository<Organization>(_context);
        var validOrder = (System.Linq.Expressions.Expression<Func<Organization, object>>)(x => x.Name);

        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.GetPaginatedAsync(
            null!, validOrder, cancellationToken: TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>(() => repository.GetPaginatedAsync(
            new PaginationParams(), null!, cancellationToken: TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.GetPaginatedAsync(
            new PaginationParams { PageNumber = 0, PageSize = 1 },
            validOrder, cancellationToken: TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.GetPaginatedAsync(
            new PaginationParams { PageNumber = 1, PageSize = 0 },
            validOrder, cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ExistsAddUpdateAndDelete_UseEntitySet()
    {
        var repository = new BaseRepository<Organization>(_context);
        var organization = new Organization("Northwind", "DOC-1", null);

        await repository.AddAsync(organization, TestContext.Current.CancellationToken);
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.True(await repository.ExistsAsync(x => x.Document == "DOC-1", TestContext.Current.CancellationToken));

        organization.Suspend();
        repository.Update(organization);
        await _context.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(global::Domain.Enums.OrganizationStatusEnum.Suspended, organization.Status);

        repository.Delete(organization);
        Assert.Equal(EntityState.Deleted, _context.Entry(organization).State);
    }

    public void Dispose() => _context.Dispose();
}
