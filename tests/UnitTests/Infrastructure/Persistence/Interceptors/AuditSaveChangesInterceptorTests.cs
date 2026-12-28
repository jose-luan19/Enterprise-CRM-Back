using Application.Interfaces.Context;
using Application.Models.User;
using Domain.Entities;
using Domain.Entities.AbstractEntities;
using Domain.Enums;
using Infrastructure.Auditing;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Task = System.Threading.Tasks.Task;

namespace UnitTests.Infrastructure.Persistence.Interceptors;

public sealed class AuditSaveChangesInterceptorTests
{
    [Fact]
    public void SavingChanges_AddsCreatedAuditForCustomer()
    {
        var actorId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        var requestAudit = new RequestAuditContext();
        requestAudit.Begin(correlationId, actorId, "POST", "/customers");
        using var db = CreateContext();
        var customer = new Customer(
            Guid.NewGuid(), "Northwind", "DOC-1", "owner@example.test", "12345",
            actorId, CustomerTypesEnum.Company, CustomerStatusEnum.Active);
        db.Customers.Add(customer);
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, requestAudit);

        interceptor.SavingChanges(CreateEventData(db), default);

        var audit = Assert.Single(db.AuditLogs.Local);
        Assert.Equal(customer.Id, audit.EntityId);
        Assert.Equal(customer.OrganizationId, audit.OrganizationId);
        Assert.Equal("Customer", audit.EntityName);
        Assert.Equal("Created", audit.Action);
        Assert.Equal(actorId, audit.UserId);
        Assert.Equal(correlationId, audit.CorrelationId);
        Assert.Contains("Northwind", audit.NewValues);
        actor.Verify(x => x.GetRequiredActor(), Times.Once);
    }

    [Fact]
    public void SavingChanges_DoesNotAddAuditWhenThereAreNoCandidates()
    {
        var actor = new Mock<ICurrentActorService>(MockBehavior.Strict);
        using var db = CreateContext();
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());

        interceptor.SavingChanges(CreateEventData(db), default);

        Assert.Empty(db.AuditLogs.Local);
        actor.VerifyNoOtherCalls();
    }

    [Fact]
    public void SavingChanges_DeduplicatesAlreadyPendingAuditEntries()
    {
        var actorId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        var requestAudit = new RequestAuditContext();
        requestAudit.Begin(correlationId, actorId, "POST", "/customers");
        using var db = CreateContext();
        db.Customers.Add(new Customer(
            Guid.NewGuid(), "Northwind", "DOC-1", "owner@example.test", "12345",
            actorId, CustomerTypesEnum.Company, CustomerStatusEnum.Active));
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, requestAudit);
        var eventData = CreateEventData(db);

        interceptor.SavingChanges(eventData, default);
        interceptor.SavingChanges(eventData, default);

        Assert.Single(db.AuditLogs.Local);
        actor.Verify(x => x.GetRequiredActor(), Times.Exactly(2));
    }

    [Fact]
    public async Task SavingChangesAsync_AddsAuditEntry()
    {
        var actorId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.System, null));
        using var db = CreateContext();
        db.Customers.Add(new Customer(
            Guid.NewGuid(), "Northwind", "DOC-1", "owner@example.test", "12345",
            actorId, CustomerTypesEnum.Company, CustomerStatusEnum.Active));
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());

        await interceptor.SavingChangesAsync(CreateEventData(db), default, TestContext.Current.CancellationToken);

        Assert.Equal(AuditActorTypesEnum.System, Assert.Single(db.AuditLogs.Local).ActorType);
    }

    [Fact]
    public async Task SavingChanges_WhenContextIsNull_DoesNothing()
    {
        var actor = new Mock<ICurrentActorService>(MockBehavior.Strict);
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());
        var eventData = CreateEventData(null!);

        interceptor.SavingChanges(eventData, default);
        await interceptor.SavingChangesAsync(eventData, default, TestContext.Current.CancellationToken);

        actor.VerifyNoOtherCalls();
    }

    [Fact]
    public void SavingChanges_OrganizationUsesOwnIdAsAuditOrganizationId()
    {
        var actorId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        using var db = CreateContext();
        var organization = new Organization("Northwind Org", "ORG-DOC", null);
        db.Organizations.Add(organization);
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());

        interceptor.SavingChanges(CreateEventData(db), default);

        var audit = Assert.Single(db.AuditLogs.Local);
        Assert.Equal(organization.Id, audit.OrganizationId);
        Assert.Equal(organization.Id, audit.EntityId);
        Assert.Equal("Organization", audit.EntityName);
        Assert.Equal("Created", audit.Action);
    }

    [Fact]
    public void SavingChanges_HardDeletedEntityProducesDeletedActionWithNullNewValues()
    {
        var actorId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        using var customDb = CreateCustomContext();
        var entity = new SensitiveFieldsEntity { OrganizationId = Guid.NewGuid(), PublicNote = "note" };
        customDb.Attach(entity);
        customDb.Remove(entity);
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());

        interceptor.SavingChanges(CreateEventData(customDb), default);

        var audit = Assert.Single(customDb.Set<AuditLog>().Local);
        Assert.Equal("Deleted", audit.Action);
        Assert.Equal("SensitiveFieldsEntity", audit.EntityName);
        Assert.NotNull(audit.OldValues);
        Assert.Contains("note", audit.OldValues!);
        Assert.Null(audit.NewValues);
        Assert.Equal(entity.OrganizationId, audit.OrganizationId);
    }

    [Fact]
    public void SavingChanges_DeletedCustomerHasDeletedActionBeforeSaveChangesPipeline()
    {
        var actorId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        using var db = CreateContext();
        var customer = CreateCustomer(actorId);
        db.Attach(customer);
        db.Customers.Remove(customer);
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());

        interceptor.SavingChanges(CreateEventData(db), default);

        var audit = Assert.Single(db.AuditLogs.Local);
        Assert.Equal("Deleted", audit.Action);
        Assert.NotNull(audit.OldValues);
        Assert.Null(audit.NewValues);
    }

    [Fact]
    public void SavingChanges_ProducesUpdatedSoftDeletedRestoredAndUpdatedWhileDeletedActions()
    {
        var actorId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        using var db = CreateContext();

        var updated = CreateCustomer(actorId, "Original");
        db.Attach(updated);
        db.Entry(updated).Property(nameof(Customer.Name)).CurrentValue = "Changed";

        var softDeleted = CreateCustomer(actorId);
        db.Attach(softDeleted);
        softDeleted.SoftDelete(actorId);

        var restored = CreateCustomer(actorId);
        restored.SoftDelete(actorId);
        db.Attach(restored);
        restored.Restore();

        var stillDeleted = CreateCustomer(actorId, "Before");
        stillDeleted.SoftDelete(actorId);
        db.Attach(stillDeleted);
        db.Entry(stillDeleted).Property(nameof(Customer.Name)).CurrentValue = "After";

        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());
        interceptor.SavingChanges(CreateEventData(db), default);

        Assert.Equal("Updated", Assert.Single(db.AuditLogs.Local, a => a.EntityId == updated.Id).Action);
        Assert.Equal("SoftDeleted", Assert.Single(db.AuditLogs.Local, a => a.EntityId == softDeleted.Id).Action);
        Assert.Equal("Restored", Assert.Single(db.AuditLogs.Local, a => a.EntityId == restored.Id).Action);
        Assert.Equal("Updated", Assert.Single(db.AuditLogs.Local, a => a.EntityId == stillDeleted.Id).Action);
    }

    [Fact]
    public void SavingChanges_ModifiedEntityWithoutEffectiveValueChangesCreatesNoAudit()
    {
        var actor = new Mock<ICurrentActorService>(MockBehavior.Strict);
        using var db = CreateContext();
        var customer = CreateCustomer(Guid.NewGuid());
        db.Attach(customer);
        db.Entry(customer).Property(nameof(Customer.IsDeleted)).IsModified = true;
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());

        interceptor.SavingChanges(CreateEventData(db), default);

        Assert.Empty(db.AuditLogs.Local);
        actor.VerifyNoOtherCalls();
    }

    [Fact]
    public void SavingChanges_FiltersAllSensitivePropertyCategories()
    {
        var actorId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        using var customDb = CreateCustomContext();
        var entity = new SensitiveFieldsEntity
        {
            OrganizationId = Guid.NewGuid(),
            PasswordHash = "old-password",
            AccessToken = "old-token",
            ClientSecret = "old-secret",
            ApiCredential = "old-credential",
            PublicNote = "old-note"
        };
        customDb.Attach(entity);
        entity.PasswordHash = "new-password";
        entity.AccessToken = "new-token";
        entity.ClientSecret = "new-secret";
        entity.ApiCredential = "new-credential";
        entity.PublicNote = "new-note";

        var interceptor = new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());
        interceptor.SavingChanges(CreateEventData(customDb), default);

        var audit = Assert.Single(customDb.Set<AuditLog>().Local);
        Assert.Equal("Updated", audit.Action);
        Assert.Contains("PublicNote", audit.NewValues!);
        Assert.Contains("new-note", audit.NewValues!);
        Assert.DoesNotContain("password", audit.NewValues!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", audit.NewValues!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", audit.NewValues!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("credential", audit.NewValues!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", audit.OldValues!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SavingChanges_DeduplicationChecksEachFieldIndependently()
    {
        var actorId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        var otherCorrelationId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        var requestAudit = new RequestAuditContext();
        requestAudit.Begin(correlationId, actorId, "POST", "/customers");
        using var db = CreateContext();
        var customer = CreateCustomer(actorId);
        db.Customers.Add(customer);
        var interceptor = new AuditSaveChangesInterceptor(actor.Object, requestAudit);

        AuditLog NewLog() => new(
            customer.OrganizationId, actorId, AuditActorTypesEnum.User,
            "Customer", customer.Id, "Created", null, null, correlationId);

        var unchangedAudit = NewLog();
        db.AuditLogs.Add(unchangedAudit);
        db.Entry(unchangedAudit).State = EntityState.Unchanged;

        var differentOrganization = NewLog();
        typeof(AuditLog).GetProperty(nameof(AuditLog.OrganizationId))!
            .SetValue(differentOrganization, Guid.NewGuid());
        db.AuditLogs.Add(differentOrganization);

        var differentEntityName = NewLog();
        typeof(AuditLog).GetProperty(nameof(AuditLog.EntityName))!
            .SetValue(differentEntityName, "OtherEntity");
        db.AuditLogs.Add(differentEntityName);

        var differentEntityId = NewLog();
        typeof(AuditLog).GetProperty(nameof(AuditLog.EntityId))!
            .SetValue(differentEntityId, Guid.NewGuid());
        db.AuditLogs.Add(differentEntityId);

        var differentAction = NewLog();
        typeof(AuditLog).GetProperty(nameof(AuditLog.Action))!
            .SetValue(differentAction, "Updated");
        db.AuditLogs.Add(differentAction);

        var differentCorrelation = NewLog();
        typeof(AuditLog).GetProperty(nameof(AuditLog.CorrelationId))!
            .SetValue(differentCorrelation, otherCorrelationId);
        db.AuditLogs.Add(differentCorrelation);

        interceptor.SavingChanges(CreateEventData(db), default);

        Assert.Contains(unchangedAudit, db.AuditLogs.Local);
        Assert.Contains(differentOrganization, db.AuditLogs.Local);
        Assert.Contains(differentEntityName, db.AuditLogs.Local);
        Assert.Contains(differentEntityId, db.AuditLogs.Local);
        Assert.Contains(differentAction, db.AuditLogs.Local);
        Assert.Contains(differentCorrelation, db.AuditLogs.Local);
        Assert.Single(db.AuditLogs.Local, a =>
            a.EntityId == customer.Id &&
            a.EntityName == "Customer" &&
            a.OrganizationId == customer.OrganizationId &&
            a.Action == "Created" &&
            a.CorrelationId == correlationId &&
            a != unchangedAudit);
    }

    [Fact]
    public void SavingChanges_DeduplicatesWithNullContextCorrelationIdAgainstNullAndNonNullEntryCorrelationIds()
    {
        var actorId = Guid.NewGuid();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.User, actorId));
        var requestAudit = new RequestAuditContext();
        using var db = CreateContext();

        var firstCustomer = CreateCustomer(actorId);
        var secondCustomer = CreateCustomer(actorId, "Second");
        db.Customers.Add(firstCustomer);
        db.Customers.Add(secondCustomer);

        var nullCorrelationMatch = new AuditLog(
            firstCustomer.OrganizationId, actorId, AuditActorTypesEnum.User,
            "Customer", firstCustomer.Id, "Created", null, null, correlationId: null);
        db.AuditLogs.Add(nullCorrelationMatch);

        var nonNullCorrelationEntry = new AuditLog(
            secondCustomer.OrganizationId, actorId, AuditActorTypesEnum.User,
            "Customer", secondCustomer.Id, "Created", null, null, correlationId: Guid.NewGuid());
        db.AuditLogs.Add(nonNullCorrelationEntry);

        var interceptor = new AuditSaveChangesInterceptor(actor.Object, requestAudit);
        interceptor.SavingChanges(CreateEventData(db), default);

        Assert.Single(db.AuditLogs.Local, a =>
            a.EntityId == firstCustomer.Id && a.Action == "Created" && a != nonNullCorrelationEntry);
        Assert.Contains(nullCorrelationMatch, db.AuditLogs.Local);
        Assert.Contains(nonNullCorrelationEntry, db.AuditLogs.Local);
        Assert.Single(db.AuditLogs.Local, a =>
            a.EntityId == secondCustomer.Id && a.Action == "Created" &&
            a.CorrelationId == null && a != nonNullCorrelationEntry);
    }

    [Fact]
    public void SavingChanges_ThrowsWhenOrganizationIdPropertyIsMissing()
    {
        using var customDb = CreateCustomContext();
        customDb.Add(new MissingOrganizationIdEntity { Name = "item" });
        var interceptor = CreateSimpleInterceptor();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            interceptor.SavingChanges(CreateEventData(customDb), default));

        Assert.Contains("cannot be audited because it has no valid organization ID mapping", exception.Message);
    }

    [Fact]
    public void SavingChanges_ThrowsWhenNullableOrganizationIdIsNull()
    {
        using var customDb = CreateCustomContext();
        customDb.Add(new NullableOrganizationIdEntity { OrganizationId = null });
        var interceptor = CreateSimpleInterceptor();

        Assert.Throws<InvalidOperationException>(() =>
            interceptor.SavingChanges(CreateEventData(customDb), default));
    }

    [Fact]
    public void SavingChanges_ThrowsWhenOrganizationIdIsEmptyGuid()
    {
        using var customDb = CreateCustomContext();
        customDb.Add(new EmptyOrganizationIdEntity { OrganizationId = Guid.Empty });
        var interceptor = CreateSimpleInterceptor();

        Assert.Throws<InvalidOperationException>(() =>
            interceptor.SavingChanges(CreateEventData(customDb), default));
    }

    [Fact]
    public void SavingChanges_DeletedEntityWithOnlySensitiveMappedPropertiesReturnsNullOldValues()
    {
        using var customDb = CreateCustomContext();
        var entity = new OnlySensitivePropertiesEntity { Token = "sensitive-token-value" };
        customDb.Attach(entity);
        customDb.Entry(entity).State = EntityState.Deleted;
        var interceptor = CreateSimpleInterceptor();

        Assert.Throws<InvalidOperationException>(() =>
            interceptor.SavingChanges(CreateEventData(customDb), default));
    }

    private static AuditSaveChangesInterceptor CreateSimpleInterceptor()
    {
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.GetRequiredActor()).Returns(new OperationActorDTO(AuditActorTypesEnum.System, null));
        return new AuditSaveChangesInterceptor(actor.Object, new RequestAuditContext());
    }

    private static Customer CreateCustomer(Guid actorId, string name = "Northwind") =>
        new(Guid.NewGuid(), name, "DOC-1", "owner@example.test", "12345",
            actorId, CustomerTypesEnum.Company, CustomerStatusEnum.Active);

    private static ApplicationDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static DbContext CreateCustomContext() =>
        new CustomAuditDbContext(new DbContextOptionsBuilder<CustomAuditDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private sealed class CustomAuditDbContext(DbContextOptions<CustomAuditDbContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AuditLog>(b =>
            {
                b.HasKey(a => a.Id);
                b.Ignore(a => a.Organization);
            });
            modelBuilder.Entity<SensitiveFieldsEntity>().HasKey(e => e.Id);
            modelBuilder.Entity<MissingOrganizationIdEntity>().HasKey(e => e.Id);
            modelBuilder.Entity<NullableOrganizationIdEntity>().HasKey(e => e.Id);
            modelBuilder.Entity<EmptyOrganizationIdEntity>().HasKey(e => e.Id);
            modelBuilder.Entity<OnlySensitivePropertiesEntity>(b =>
            {
                b.HasKey(e => e.Token);
                b.Ignore(e => e.Id);
                b.Ignore(e => e.CreatedAt);
                b.Ignore(e => e.UpdatedAt);
            });
        }
    }

    public sealed class SensitiveFieldsEntity : BaseEntity
    {
        public Guid OrganizationId { get; set; }
        public string PasswordHash { get; set; } = string.Empty;
        public string AccessToken { get; set; } = string.Empty;
        public string ClientSecret { get; set; } = string.Empty;
        public string ApiCredential { get; set; } = string.Empty;
        public string PublicNote { get; set; } = string.Empty;
    }

    public sealed class MissingOrganizationIdEntity : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
    }

    public sealed class NullableOrganizationIdEntity : BaseEntity
    {
        public Guid? OrganizationId { get; set; }
    }

    public sealed class EmptyOrganizationIdEntity : BaseEntity
    {
        public Guid OrganizationId { get; set; }
    }

    public sealed class OnlySensitivePropertiesEntity : BaseEntity
    {
        public string Token { get; set; } = string.Empty;
    }

    private static DbContextEventData CreateEventData(DbContext context) =>
        new(null!, null!, context);
}
