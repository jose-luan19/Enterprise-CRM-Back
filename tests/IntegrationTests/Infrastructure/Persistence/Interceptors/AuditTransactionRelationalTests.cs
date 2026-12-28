using Application.Interfaces.Context;
using Application.Models.User;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Auditing;
using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SystemTask = System.Threading.Tasks.Task;

namespace IntegrationTests.Infrastructure.Persistence.Interceptors;

public class AuditTransactionRelationalTests
{
    [Fact]
    public async SystemTask AuditInsertFailure_RollsBackSoftDelete()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken: TestContext.Current.CancellationToken);
        var actorService = new SystemActorService();
        var requestAuditContext = new RequestAuditContext();
        requestAuditContext.Begin(Guid.NewGuid(), null, "DELETE", "/customers/{id}");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(new AuditSaveChangesInterceptor(actorService, requestAuditContext))
            .Options;
        Guid customerId;

        await using (var context = new ApplicationDbContext(options, actorService))
        {
            await context.Database.EnsureCreatedAsync(cancellationToken: TestContext.Current.CancellationToken);

            var organization = new Organization("Transaction Test Org", "ORG-TRANSACTION", null);
            context.Organizations.Add(organization);

            var creatorUserId = Guid.NewGuid();
            context.Users.Add(new ApplicationUser
            {
                Id = creatorUserId,
                UserName = "transaction-user",
                FirstName = "Transaction",
                LastName = "User"
            });

            var customer = new Customer(
                organization.Id, "Transaction Customer", "TX-001", "tx@example.test", "123",
                creatorUserId, CustomerTypesEnum.Company, CustomerStatusEnum.Active);
            context.Customers.Add(customer);
            await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
            customerId = customer.Id;

            await context.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER FailAuditInsert BEFORE INSERT ON AuditLogs " +
                "BEGIN SELECT RAISE(FAIL, 'audit insert failed'); END;", cancellationToken: TestContext.Current.CancellationToken);

            context.Customers.Remove(customer);
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken));
        }

        await using var verificationContext = new ApplicationDbContext(options, actorService);
        var persistedCustomer = await verificationContext.Customers
            .SingleAsync(customer => customer.Id == customerId, cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(persistedCustomer.IsDeleted);
        Assert.DoesNotContain(
            await verificationContext.AuditLogs.ToListAsync(cancellationToken: TestContext.Current.CancellationToken),
            auditLog => auditLog.Action == "SoftDeleted");
    }

    [Fact]
    public async SystemTask SaveChanges_AuditsEffectiveChangesWithCorrelationIdOnly()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken: TestContext.Current.CancellationToken);

        var actorService = new SystemActorService();
        var correlationId = Guid.NewGuid();
        var requestAuditContext = new RequestAuditContext();
        requestAuditContext.Begin(correlationId, null, "PUT", "/organizations/{id}");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(new AuditSaveChangesInterceptor(actorService, requestAuditContext))
            .Options;

        await using var context = new ApplicationDbContext(options, actorService);
        await context.Database.EnsureCreatedAsync(cancellationToken: TestContext.Current.CancellationToken);

        var organization = new Organization("Audit Test Org", "ORG-AUDIT-TEST", null);
        context.Organizations.Add(organization);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        SetValue(context, organization, nameof(Organization.Name), "Updated Audit Test Org");
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        context.Entry(organization).Property(nameof(Organization.Name)).IsModified = true;
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        var auditLogs = await context.AuditLogs
            .OrderBy(auditLog => auditLog.CreatedAt)
            .ToListAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new[] { "Created", "Updated" }, auditLogs.Select(auditLog => auditLog.Action));
        Assert.All(auditLogs, auditLog => Assert.Equal(correlationId, auditLog.CorrelationId));
        Assert.Contains("Audit Test Org", auditLogs[0].NewValues);
        Assert.Contains("Audit Test Org", auditLogs[1].OldValues);
        Assert.Contains("Updated Audit Test Org", auditLogs[1].NewValues);
    }

    private static void SetValue<TEntity, TValue>(
        ApplicationDbContext context,
        TEntity entity,
        string propertyName,
        TValue value) where TEntity : class
    {
        context.Entry(entity).Property<TValue>(propertyName).CurrentValue = value;
    }

    private sealed class SystemActorService : ICurrentActorService
    {
        public OperationActorDTO GetRequiredActor() =>
            new(AuditActorTypesEnum.System, null);

        public IDisposable UseSystemActor() => throw new NotSupportedException();
        public IDisposable UseUserActor(Guid userId) => throw new NotSupportedException();

    }
}
