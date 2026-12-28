using Application.Interfaces.Context;
using Application.Models.User;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Task = System.Threading.Tasks.Task;
using DomainTask = Domain.Entities.Task;

namespace UnitTests.Infrastructure.Persistence.Conventions;

public sealed class DatabaseConventionsTests
{
    [Fact]
    public void Apply_UsesCrmSchemaAndRegistersSoftDeleteFilters()
    {
        var builder = new ModelBuilder();
        builder.Entity<Customer>();
        builder.Entity<Activity>();
        builder.Entity<Opportunity>();
        builder.Entity<DomainTask>();

        DatabaseConventions.Apply(builder);

        Assert.Equal("crm", builder.Model.GetDefaultSchema());
        Assert.NotEmpty(builder.Model.FindEntityType(typeof(Customer))!.GetDeclaredQueryFilters());
        Assert.NotEmpty(builder.Model.FindEntityType(typeof(Activity))!.GetDeclaredQueryFilters());
        Assert.NotEmpty(builder.Model.FindEntityType(typeof(Opportunity))!.GetDeclaredQueryFilters());
        Assert.NotEmpty(builder.Model.FindEntityType(typeof(DomainTask))!.GetDeclaredQueryFilters());
    }

    [Fact]
    public async Task PrepareDeleteOperations_SoftDeletesCustomerWithCurrentActor()
    {
        var actorId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        using var db = CreateContext();
        var customer = CreateCustomer(actorId);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.Customers.Remove(customer);

        DatabaseConventions.PrepareDeleteOperations(actor.Object, db);

        Assert.True(customer.IsDeleted);
        Assert.Equal(actorId, customer.DeletedByUserId);
        Assert.Equal(EntityState.Modified, db.Entry(customer).State);
        actor.Verify(x => x.GetRequiredActor(), Times.Once);
    }

    [Fact]
    public async Task PrepareDeleteOperations_RequiresActorForSoftDeletion()
    {
        using var db = CreateContext();
        var customer = CreateCustomer(Guid.NewGuid());
        db.Customers.Add(customer);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.Customers.Remove(customer);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConventions.PrepareDeleteOperations(null, db));

        Assert.Contains("actor service is required", exception.Message);
        Assert.False(customer.IsDeleted);
    }

    [Fact]
    public async Task PrepareDeleteOperations_RejectsPhysicalDeletionOfOrganization()
    {
        using var db = CreateContext();
        var organization = new Organization("Northwind", "DOC-1", null);
        db.Organizations.Add(organization);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.Organizations.Remove(organization);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConventions.PrepareDeleteOperations(null, db));

        Assert.Contains("Physical deletion", exception.Message);
    }

    [Fact]
    public async Task PrepareDeleteOperations_RejectsModificationOfAuditLog()
    {
        var actorId = Guid.NewGuid();
        using var db = CreateContext();
        var organization = new Organization("Northwind", "DOC-1", null);
        db.Organizations.Add(organization);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var audit = new AuditLog(
            organization.Id, actorId, AuditActorTypesEnum.User,
            "Customer", Guid.NewGuid(), "Created");
        db.AuditLogs.Add(audit);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.Entry(audit).State = EntityState.Modified;

        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConventions.PrepareDeleteOperations(null, db));

        Assert.Contains("Audit log records cannot be modified", exception.Message);
    }

    [Fact]
    public async Task PrepareDeleteOperations_RequiresActorToRestoreSoftDeletedCustomer()
    {
        var actorId = Guid.NewGuid();
        using var db = CreateContext();
        var customer = CreateCustomer(actorId);
        db.Customers.Add(customer);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        customer.SoftDelete(actorId);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        customer.Restore();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConventions.PrepareDeleteOperations(null, db));

        Assert.Contains("actor service is required", exception.Message);
    }

    private static ApplicationDbContext CreateContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static Customer CreateCustomer(Guid actorId) => new(
        Guid.NewGuid(), "Northwind", "DOC-1", "owner@example.test", "12345",
        actorId, CustomerTypesEnum.Company, CustomerStatusEnum.Active);
}
