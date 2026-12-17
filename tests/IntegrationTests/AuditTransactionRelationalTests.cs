using Application.Interfaces;
using Application.Models.User;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity;
using Infrastructure.Persistence.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SystemTask = System.Threading.Tasks.Task;

namespace IntegrationTests;

public class AuditTransactionRelationalTests
{
    [Fact]
    public async SystemTask AuditInsertFailure_RollsBackSoftDelete()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        var actorService = new SystemActorService();
        Guid customerId;

        await using (var context = new ApplicationDbContext(options, actorService))
        {
            await context.Database.EnsureCreatedAsync();

            var organization = new Organization();
            context.Organizations.Add(organization);
            SetValue(context, organization, nameof(Organization.Name), "Transaction Test Org");
            SetValue(context, organization, nameof(Organization.Document), "ORG-TRANSACTION");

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
            await context.SaveChangesAsync();
            customerId = customer.Id;

            await context.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER FailAuditInsert BEFORE INSERT ON AuditLog " +
                "BEGIN SELECT RAISE(FAIL, 'audit insert failed'); END;");

            context.Customers.Remove(customer);
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        await using var verificationContext = new ApplicationDbContext(options, actorService);
        var persistedCustomer = await verificationContext.Customers
            .SingleAsync(customer => customer.Id == customerId);

        Assert.False(persistedCustomer.IsDeleted);
        Assert.Empty(await verificationContext.AuditLogs.ToListAsync());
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
        public OperationActor GetRequiredActor() =>
            new(AuditActorTypesEnum.System, null);

        public IDisposable UseSystemActor() => throw new NotSupportedException();
    }
}
