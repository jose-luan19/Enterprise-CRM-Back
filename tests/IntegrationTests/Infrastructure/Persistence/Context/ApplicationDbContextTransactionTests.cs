using System.Data;
using Application.Interfaces.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace IntegrationTests.Infrastructure.Persistence.Context;

public sealed class ApplicationDbContextTransactionTests
{
    [Fact]
    public async Task UnitOfWork_Commit_PersistsAcrossIndependentConnections()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"crm-uow-{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={dbPath}";
        var ct = TestContext.Current.CancellationToken;

        try
        {
            await using (var seed = new ApplicationDbContext(CreateOptions(connectionString)))
            {
                await seed.Database.EnsureCreatedAsync(ct);
            }

            await using var db = new ApplicationDbContext(CreateOptions(connectionString));
            IUnitOfWork unitOfWork = db;

            await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            db.Organizations.Add(new Organization("Committed Tenant", "TENANT-COMMIT", null));
            await unitOfWork.SaveChangesAsync(ct);

            // Uncommitted data is not visible to another connection while the transaction is open.
            await using (var outside = new ApplicationDbContext(CreateOptions(connectionString)))
            {
                Assert.Empty(await outside.Organizations.AsNoTracking().ToListAsync(ct));
            }

            await unitOfWork.CommitTransactionAsync(ct);
            Assert.Null(db.Database.CurrentTransaction);

            await using var verify = new ApplicationDbContext(CreateOptions(connectionString));
            var persisted = Assert.Single(await verify.Organizations.AsNoTracking().ToListAsync(ct));
            Assert.Equal("TENANT-COMMIT", persisted.Document);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task UnitOfWork_Rollback_DiscardsChangesAndResetsContextForNextTransaction()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        var ct = TestContext.Current.CancellationToken;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(ct);
        IUnitOfWork unitOfWork = db;

        await unitOfWork.RollbackTransactionAsync(ct);

        await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        db.Organizations.Add(new Organization("Aborted Tenant", "TENANT-ABORT", null));
        await unitOfWork.SaveChangesAsync(ct);
        await unitOfWork.RollbackTransactionAsync(ct);
        Assert.Null(db.Database.CurrentTransaction);

        db.ChangeTracker.Clear();

        await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        db.Organizations.Add(new Organization("Kept Tenant", "TENANT-KEPT", null));
        await unitOfWork.SaveChangesAsync(ct);
        await unitOfWork.CommitTransactionAsync(ct);

        await using var verify = new ApplicationDbContext(options);
        var persisted = Assert.Single(await verify.Organizations.AsNoTracking().ToListAsync(ct));
        Assert.Equal("TENANT-KEPT", persisted.Document);
    }

    [Fact]
    public async Task UnitOfWork_ConcurrentTransactionAndCommitWithoutBegin_ThrowExpectedExceptions()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        var ct = TestContext.Current.CancellationToken;
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(ct);
        IUnitOfWork unitOfWork = db;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            unitOfWork.CommitTransactionAsync(ct));

        await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var beginAgain = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct));
        Assert.Equal("A transaction is already active.", beginAgain.Message);

        await unitOfWork.CommitTransactionAsync(ct);
        Assert.Null(db.Database.CurrentTransaction);
    }

    private static DbContextOptions<ApplicationDbContext> CreateOptions(string connectionString) =>
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connectionString)
            .Options;
}
