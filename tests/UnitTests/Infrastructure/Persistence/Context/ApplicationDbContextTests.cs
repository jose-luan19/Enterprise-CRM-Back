using System.Data;
using Application.Interfaces.Context;
using Application.Interfaces.Repositories;
using Application.Models.User;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Task = System.Threading.Tasks.Task;

namespace UnitTests.Infrastructure.Persistence.Context;

public sealed class ApplicationDbContextTests
{
    [Fact]
    public void DbSets_AreExposedByContext()
    {
        using var db = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options);

        Assert.NotNull(db.Organizations);
        Assert.NotNull(db.Customers);
        Assert.NotNull(db.Opportunities);
        Assert.NotNull(db.PipelineStages);
        Assert.NotNull(db.OrganizationMembers);
        Assert.NotNull(db.OrganizationRoles);
        Assert.NotNull(db.OrganizationInvitations);
        Assert.NotNull(db.Tasks);
        Assert.NotNull(db.Activities);
        Assert.NotNull(db.AuditLogs);
    }

    [Fact]
    public async Task SaveChangesAsync_DefaultOverload_SoftDeletesEntityWithCurrentActor()
    {
        var actorId = Guid.NewGuid();
        var actor = CreateActor(actorId);
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);

        var organizationId = await SeedCustomerAsync(options, actorId);
        await using (var db = new ApplicationDbContext(options, actor.Object))
        {
            var customer = await db.Customers.SingleAsync(TestContext.Current.CancellationToken);
            db.Customers.Remove(customer);

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            Assert.True(customer.IsDeleted);
            Assert.Equal(actorId, customer.DeletedByUserId);
            Assert.Equal(organizationId, customer.OrganizationId);
            Assert.Empty(await db.Customers.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Single(await db.Customers.IgnoreQueryFilters().ToListAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task SaveChanges_DefaultOverload_SoftDeletesEntity()
    {
        var actorId = Guid.NewGuid();
        var actor = CreateActor(actorId);
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);

        await using (var seed = new ApplicationDbContext(options, actor.Object))
        {
            await seed.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            var (organizationId, userId) = AddOrganizationAndUser(seed, actorId);
            seed.Customers.Add(CreateCustomer(organizationId, userId));
            seed.SaveChanges();
        }

        await using (var db = new ApplicationDbContext(options, actor.Object))
        {
            var customer = await db.Customers.SingleAsync(TestContext.Current.CancellationToken);
            db.Customers.Remove(customer);

            var affected = db.SaveChanges();

            Assert.True(affected > 0);
            Assert.True(customer.IsDeleted);
            Assert.Equal(actorId, customer.DeletedByUserId);
            Assert.Empty(await db.Customers.ToListAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task SaveChanges_AcceptAllChangesFalse_PersistsSoftDeleteWithoutResettingState()
    {
        var actorId = Guid.NewGuid();
        var actor = CreateActor(actorId);
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);
        await using var db = new ApplicationDbContext(options, actor.Object);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var (organizationId, userId) = AddOrganizationAndUser(db, actorId);
        var customer = CreateCustomer(organizationId, userId);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(customer.IsDeleted);

        db.Customers.Remove(customer);
        await db.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(customer.IsDeleted);
        Assert.Equal(EntityState.Modified, db.Entry(customer).State);
    }

    [Fact]
    public async Task SaveChangesAsync_AcceptAllChangesFalse_PersistsSoftDeleteWithoutResettingState()
    {
        var actorId = Guid.NewGuid();
        var actor = CreateActor(actorId);
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);
        await using var db = new ApplicationDbContext(options, actor.Object);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var (organizationId, userId) = AddOrganizationAndUser(db, actorId);
        var customer = CreateCustomer(organizationId, userId);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken: TestContext.Current.CancellationToken);

        db.Customers.Remove(customer);
        await db.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(customer.IsDeleted);
        Assert.Equal(EntityState.Modified, db.Entry(customer).State);
    }

    [Fact]
    public async Task SaveChanges_WhenActorServiceIsMissing_BlocksSoftDeletion()
    {
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);
        await using (var seed = new ApplicationDbContext(options))
        {
            await seed.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            var (organizationId, userId) = AddOrganizationAndUser(seed, Guid.NewGuid());
            seed.Customers.Add(CreateCustomer(organizationId, userId));
            await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var db = new ApplicationDbContext(options);
        var tracked = await db.Customers.SingleAsync(TestContext.Current.CancellationToken);
        db.Customers.Remove(tracked);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            db.SaveChangesAsync(TestContext.Current.CancellationToken));

        Assert.Contains("actor service is required", exception.Message);
        Assert.False(tracked.IsDeleted);
    }

    [Fact]
    public async Task SaveChanges_WhenPhysicallyDeletingNonSoftDeletableEntity_ThrowsInvalidOperationException()
    {
        var actor = CreateActor(Guid.NewGuid());
        await using var connection = await OpenSqliteConnectionAsync();
        await using var db = new ApplicationDbContext(CreateSqliteOptions(connection), actor.Object);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var organization = new Organization("Org", "DOC-99", null);
        db.Organizations.Add(organization);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        db.Organizations.Remove(organization);

        var exception = Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        Assert.Contains("Physical deletion", exception.Message);
    }

    [Fact]
    public async Task SaveChanges_WhenModifyingAuditLog_ThrowsInvalidOperationException()
    {
        var actor = CreateActor(Guid.NewGuid());
        await using var connection = await OpenSqliteConnectionAsync();
        await using var db = new ApplicationDbContext(CreateSqliteOptions(connection), actor.Object);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var (organizationId, userId) = AddOrganizationAndUser(db, Guid.NewGuid());
        var auditLog = new AuditLog(
            organizationId, userId, AuditActorTypesEnum.User, nameof(Customer), Guid.NewGuid(), "Created");
        db.AuditLogs.Add(auditLog);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        db.Entry(auditLog).Property(entry => entry.Action).CurrentValue = "Tampered";

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Contains("Audit log records cannot be modified", exception.Message);
    }

    [Fact]
    public async Task Transaction_CommitAsync_PersistsChangesAndAllowsSubsequentTransactions()
    {
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        IUnitOfWork unitOfWork = db;
        var ct = TestContext.Current.CancellationToken;

        await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        Assert.NotNull(db.Database.CurrentTransaction);
        db.Organizations.Add(new Organization("Committed Org", "DOC-COMMIT", null));
        await unitOfWork.SaveChangesAsync(ct);
        await unitOfWork.CommitTransactionAsync(ct);

        Assert.Null(db.Database.CurrentTransaction);

        await using (var verify = new ApplicationDbContext(options))
        {
            Assert.Single(await verify.Organizations.ToListAsync(ct));
        }

        await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        db.Organizations.Add(new Organization("Second Org", "DOC-SECOND", null));
        await unitOfWork.SaveChangesAsync(ct);
        await unitOfWork.CommitTransactionAsync(ct);

        await using var verifyAll = new ApplicationDbContext(options);
        Assert.Equal(2, await verifyAll.Organizations.CountAsync(ct));
    }

    [Fact]
    public async Task Transaction_RollbackAsync_DiscardsChangesAndClearsActiveTransaction()
    {
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        IUnitOfWork unitOfWork = db;
        var ct = TestContext.Current.CancellationToken;

        await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        db.Organizations.Add(new Organization("RolledBack Org", "DOC-ROLLBACK", null));
        await unitOfWork.SaveChangesAsync(ct);

        await unitOfWork.RollbackTransactionAsync(ct);

        Assert.Null(db.Database.CurrentTransaction);
        db.ChangeTracker.Clear();

        await using (var verify = new ApplicationDbContext(options))
        {
            Assert.Empty(await verify.Organizations.ToListAsync(ct));
        }

        await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await unitOfWork.RollbackTransactionAsync(ct);
        Assert.Null(db.Database.CurrentTransaction);
    }

    [Fact]
    public async Task BeginTransactionAsync_WhenTransactionAlreadyActive_ThrowsAndKeepsExistingTransaction()
    {
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var ct = TestContext.Current.CancellationToken;

        await db.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var existingTransaction = db.Database.CurrentTransaction;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            db.BeginTransactionAsync(IsolationLevel.Serializable, ct));

        Assert.Equal("A transaction is already active.", exception.Message);
        Assert.Same(existingTransaction, db.Database.CurrentTransaction);

        await db.RollbackTransactionAsync(ct);
    }

    [Fact]
    public async Task CommitTransactionAsync_WhenNoTransactionActive_ThrowsInvalidOperationException()
    {
        await using var connection = await OpenSqliteConnectionAsync();
        await using var db = new ApplicationDbContext(CreateSqliteOptions(connection));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            db.CommitTransactionAsync(TestContext.Current.CancellationToken));

        Assert.Equal("There is no active transaction.", exception.Message);
    }

    [Fact]
    public async Task RollbackTransactionAsync_WhenNoTransactionActive_IsANoOp()
    {
        await using var connection = await OpenSqliteConnectionAsync();
        await using var db = new ApplicationDbContext(CreateSqliteOptions(connection));

        await db.RollbackTransactionAsync(TestContext.Current.CancellationToken);

        Assert.Null(db.Database.CurrentTransaction);
    }

    [Fact]
    public async Task CommitTransactionAsync_WhenCommitThrows_StillDisposesAndClearsTransaction()
    {
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var ct = TestContext.Current.CancellationToken;

        await db.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.CommitTransactionAsync(cts.Token));

        Assert.Null(db.Database.CurrentTransaction);
        await db.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.RollbackTransactionAsync(ct);
    }

    [Fact]
    public async Task RollbackTransactionAsync_WhenRollbackThrows_StillDisposesAndClearsTransaction()
    {
        await using var connection = await OpenSqliteConnectionAsync();
        var options = CreateSqliteOptions(connection);
        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var ct = TestContext.Current.CancellationToken;

        await db.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.RollbackTransactionAsync(cts.Token));

        Assert.Null(db.Database.CurrentTransaction);
        await db.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.RollbackTransactionAsync(ct);
    }

    private static async Task<Guid> SeedCustomerAsync(
        DbContextOptions<ApplicationDbContext> options,
        Guid actorId)
    {
        await using var db = new ApplicationDbContext(options, CreateActor(actorId).Object);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var (organizationId, userId) = AddOrganizationAndUser(db, actorId);
        db.Customers.Add(CreateCustomer(organizationId, userId));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return organizationId;
    }

    private static (Guid OrganizationId, Guid UserId) AddOrganizationAndUser(
        ApplicationDbContext db,
        Guid userId)
    {
        var organization = new Organization("Acme Org", "ORG-" + userId.ToString("N")[..10], null);
        var user = new ApplicationUser
        {
            Id = userId,
            UserName = $"user-{userId:N}@example.test",
            Email = $"user-{userId:N}@example.test",
            FirstName = "Test",
            LastName = "User"
        };
        db.Organizations.Add(organization);
        db.Users.Add(user);
        return (organization.Id, user.Id);
    }

    private static Customer CreateCustomer(Guid organizationId, Guid userId) => new(
        organizationId, "Acme", "123", "acme@test.com", "555",
        userId, CustomerTypesEnum.Company, CustomerStatusEnum.Active);

    private static Mock<ICurrentActorService> CreateActor(Guid userId)
    {
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(item => item.GetRequiredActor())
            .Returns(new OperationActorDTO(AuditActorTypesEnum.User, userId));
        return actor;
    }

    private static DbContextOptions<ApplicationDbContext> CreateSqliteOptions(SqliteConnection connection) =>
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

    private static async Task<SqliteConnection> OpenSqliteConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return connection;
    }
}
