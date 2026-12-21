using System.Security.Claims;
using Application.Interfaces.Services;
using Application.Models.User;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Auditing;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using CrmTask = Domain.Entities.Task;
using SystemTask = System.Threading.Tasks.Task;

namespace IntegrationTests;

public class SoftDeleteIntegrationTests
{
    [Fact]
    public async SystemTask Customer_Delete_Is_SoftAnd_Hidden_But_AdministrativelyRecoverable()
    {
        var actorUserId = Guid.NewGuid();
        await using var context = CreateContext(actorUserId);
        var customer = new Customer(
            Guid.NewGuid(), "Acme", "123", "acme@test.com", "555",
            Guid.NewGuid(), CustomerTypesEnum.Company, CustomerStatusEnum.Active);

        context.Customers.Add(customer);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken );

        context.Customers.Remove(customer);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(customer.IsDeleted);
        Assert.NotNull(customer.DeletedAt);
        Assert.True(customer.DeletedByUserId.HasValue);
        Assert.Equal(DateTimeKind.Utc, customer.DeletedAt.Value.Kind);
        Assert.Empty(await context.Customers.ToListAsync(cancellationToken: TestContext.Current.CancellationToken));

        var auditLog = await context.AuditLogs.SingleAsync(log => log.Action == "SoftDeleted", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(customer.DeletedByUserId, auditLog.UserId);
        Assert.Equal(AuditActorTypesEnum.User, auditLog.ActorType);
        Assert.Equal(nameof(Customer), auditLog.EntityName);
        Assert.Equal(customer.Id, auditLog.EntityId);
        Assert.Equal(customer.OrganizationId, auditLog.OrganizationId);

        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, await context.AuditLogs.CountAsync(cancellationToken: TestContext.Current.CancellationToken));

        var deleted = await context.Customers
            .IgnoreQueryFilters()
            .SingleAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(deleted.IsDeleted);

        deleted.Restore();
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Single(await context.Customers.ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(3, await context.AuditLogs.CountAsync(cancellationToken: TestContext.Current.CancellationToken));

        var restoreAuditLog = await context.AuditLogs.SingleAsync(log => log.Action == "Restored", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(actorUserId, restoreAuditLog.UserId);
        Assert.Equal(AuditActorTypesEnum.User, restoreAuditLog.ActorType);
        Assert.Equal(nameof(Customer), restoreAuditLog.EntityName);
        Assert.Equal(customer.Id, restoreAuditLog.EntityId);
        Assert.Equal(customer.OrganizationId, restoreAuditLog.OrganizationId);
    }

    [Fact]
    public void HttpActorService_RequiresIdentity_AndSupportsExplicitSystemScope()
    {
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        };
        var actorService = new HttpContextCurrentActorService(accessor);

        Assert.Throws<InvalidOperationException>(() => actorService.GetRequiredActor());

        using (actorService.UseSystemActor())
        {
            Assert.Equal(AuditActorTypesEnum.System, actorService.GetRequiredActor().Type);
            Assert.Null(actorService.GetRequiredActor().UserId);
        }

        var userId = Guid.NewGuid();
        accessor.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", userId.ToString())], "test-authentication"));

        var userActor = actorService.GetRequiredActor();
        Assert.Equal(AuditActorTypesEnum.User, userActor.Type);
        Assert.Equal(userId, userActor.UserId);
    }

    [Fact]
    public async SystemTask SystemActor_Is_Recorded_Without_FakeUserId()
    {
        await using var context = CreateContext(
            new OperationActorDTO(AuditActorTypesEnum.System, null));
        var customer = new Customer(
            Guid.NewGuid(), "System", "789", "system@test.com", "222",
            Guid.NewGuid(), CustomerTypesEnum.Company, CustomerStatusEnum.Active);

        context.Customers.Add(customer);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        context.Customers.Remove(customer);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        var auditLog = await context.AuditLogs.SingleAsync(log => log.Action == "SoftDeleted", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(AuditActorTypesEnum.System, auditLog.ActorType);
        Assert.Null(auditLog.UserId);
        Assert.Null(customer.DeletedByUserId);
    }

    [Fact]
    public async SystemTask SoftDelete_Without_Actor_Fails_Without_PersistingDeletion()
    {
        await using var context = CreateContextWithoutActor();
        var customer = new Customer(
            Guid.NewGuid(), "Acme", "123", "acme@test.com", "555",
            Guid.NewGuid(), CustomerTypesEnum.Company, CustomerStatusEnum.Active);

        context.Customers.Add(customer);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        context.Customers.Remove(customer);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.False(customer.IsDeleted);
        Assert.Single(await context.Customers.ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(await context.AuditLogs.ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async SystemTask Inactive_Customer_Is_Not_Treated_AsDeleted()
    {
        await using var context = CreateContext(Guid.NewGuid());
        var customer = new Customer(
            Guid.NewGuid(), "Inactive", "456", "inactive@test.com", "111",
            Guid.NewGuid(), CustomerTypesEnum.Individual, CustomerStatusEnum.Inactive);

        context.Customers.Add(customer);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Single(await context.Customers.ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(customer.IsDeleted);
    }

    [Fact]
    public async SystemTask Opportunity_Delete_Is_Soft_And_Hides_HistoricalRecord()
    {
        await using var context = CreateContext(Guid.NewGuid());
        var opportunity = new Opportunity(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "Enterprise deal", "USD", OpportunityStatusEnum.Open);

        context.Opportunities.Add(opportunity);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        context.Opportunities.Remove(opportunity);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(await context.Opportunities.ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.True((await context.Opportunities.IgnoreQueryFilters().SingleAsync(cancellationToken: TestContext.Current.CancellationToken)).IsDeleted);
    }

    [Fact]
    public async SystemTask Task_Delete_Is_Soft_And_Hides_OperationalRecord()
    {
        await using var context = CreateContext(Guid.NewGuid());
        var task = new CrmTask(
            Guid.NewGuid(), "Call customer", TaskStatusEnum.Pending, TaskPriorityEnum.High);

        context.Tasks.Add(task);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        context.Tasks.Remove(task);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(await context.Tasks.ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.True((await context.Tasks.IgnoreQueryFilters().SingleAsync(cancellationToken: TestContext.Current.CancellationToken)).IsDeleted);
    }

    [Fact]
    public async SystemTask AuditLog_Cannot_Be_PhysicallyDeleted_ByNormalOperation()
    {
        await using var context = CreateContext(Guid.NewGuid());
        var auditLog = new AuditLog(
            Guid.NewGuid(), Guid.NewGuid(), AuditActorTypesEnum.User,
            nameof(Customer), Guid.NewGuid(), "Updated");

        context.AuditLogs.Add(auditLog);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        context.AuditLogs.Remove(auditLog);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async SystemTask AuditLog_Cannot_Be_Modified_ByNormalOperation()
    {
        await using var context = CreateContext(Guid.NewGuid());
        var auditLog = new AuditLog(
            Guid.NewGuid(), Guid.NewGuid(), AuditActorTypesEnum.User,
            nameof(Customer), Guid.NewGuid(), "Updated");

        context.AuditLogs.Add(auditLog);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        context.Entry(auditLog).Property(entry => entry.Action).CurrentValue = "Tampered";

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async SystemTask RefreshToken_Can_Be_PhysicallyDeleted()
    {
        await using var context = CreateContext(Guid.NewGuid());
        var refreshToken = new RefreshToken(
            Guid.NewGuid(), Guid.NewGuid().ToString("N"), DateTime.UtcNow.AddDays(1));

        context.RefreshTokens.Add(refreshToken);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        context.RefreshTokens.Remove(refreshToken);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(await context.RefreshTokens.ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    private static ApplicationDbContext CreateContext(Guid userId)
    {
        return CreateContext(new OperationActorDTO(AuditActorTypesEnum.User, userId));
    }

    private static ApplicationDbContext CreateContext(OperationActorDTO actor)
    {
        var actorService = new TestCurrentActorService(actor);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .AddInterceptors(new AuditSaveChangesInterceptor(actorService, new RequestAuditContext()))
            .Options;

        return new ApplicationDbContext(options, actorService);
    }

    private static ApplicationDbContext CreateContextWithoutActor()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new ApplicationDbContext(options);
    }

    private sealed class TestCurrentActorService : ICurrentActorService
    {
        private readonly OperationActorDTO _actor;

        public TestCurrentActorService(OperationActorDTO actor)
        {
            _actor = actor;
        }

        public OperationActorDTO GetRequiredActor() => _actor;

        public IDisposable UseSystemActor() => throw new NotSupportedException();
    }
}
