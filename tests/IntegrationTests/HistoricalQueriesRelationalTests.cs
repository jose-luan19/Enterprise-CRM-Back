using Application.Interfaces.Context;
using Application.Models.User;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Auditing;
using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Extensions;
using Infrastructure.Persistence.Interceptors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SystemTask = System.Threading.Tasks.Task;

namespace IntegrationTests;

public class HistoricalQueriesRelationalTests
{
    [Fact]
    public async SystemTask SoftDeletedCustomer_IsHiddenNormally_ButHistoricalOpportunityAndActivityRemainAvailable()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken: TestContext.Current.CancellationToken);

        Guid organizationId;
        Guid customerId;
        Guid opportunityId;
        Guid activityId;

        await using (var setupContext = CreateContext(connection))
        {
            await setupContext.Database.EnsureCreatedAsync(cancellationToken: TestContext.Current.CancellationToken);

            var organization = new Organization("Test Organization", "ORG-001", null);
            setupContext.Organizations.Add(organization);

            var pipelineStage = new PipelineStage();
            setupContext.PipelineStages.Add(pipelineStage);
            SetValue(setupContext, pipelineStage, nameof(PipelineStage.OrganizationId), organization.Id);
            SetValue(setupContext, pipelineStage, nameof(PipelineStage.Name), "Open");
            SetValue(setupContext, pipelineStage, nameof(PipelineStage.DisplayOrder), 1);

            var creatorUserId = Guid.NewGuid();
            setupContext.Users.Add(new ApplicationUser
            {
                Id = creatorUserId,
                UserName = "history-user",
                FirstName = "History",
                LastName = "User"
            });

            var customer = new Customer(
                organization.Id, "Historical Customer", "C-001", "history@example.test", "123",
                creatorUserId, CustomerTypesEnum.Company, CustomerStatusEnum.Active);

            var opportunity = new Opportunity(
                organization.Id, customer.Id, pipelineStage.Id,
                "Historical Deal", "USD", OpportunityStatusEnum.Open);

            var activity = new Activity();
            setupContext.Activities.Add(activity);
            SetValue(setupContext, activity, nameof(Activity.OrganizationId), organization.Id);
            SetValue(setupContext, activity, nameof(Activity.CustomerId), customer.Id);
            SetValue(setupContext, activity, nameof(Activity.UserId), creatorUserId);
            SetValue(setupContext, activity, nameof(Activity.Type), ActivityTypesEnum.Call);
            SetValue(setupContext, activity, nameof(Activity.Subject), "Historical call");
            SetValue(setupContext, activity, nameof(Activity.OccurredAt), DateTime.UtcNow);

            setupContext.Customers.Add(customer);
            setupContext.Opportunities.Add(opportunity);
            await setupContext.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

            organizationId = organization.Id;
            customerId = customer.Id;
            opportunityId = opportunity.Id;
            activityId = activity.Id;

            setupContext.Customers.Remove(customer);
            await setupContext.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        }

        await using var queryContext = CreateContext(connection);

        Assert.Empty(await queryContext.Customers
            .Where(customer => customer.Id == customerId)
            .ToListAsync(cancellationToken: TestContext.Current.CancellationToken));

        var administrativeCustomer = await queryContext.Customers
            .IgnoreQueryFilters()
            .SingleAsync(customer => customer.Id == customerId, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(administrativeCustomer.IsDeleted);

        var historicalOpportunity = await queryContext.Opportunities
            .IncludeCustomerForHistory()
            .SingleAsync(opportunity => opportunity.Id == opportunityId, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(customerId, historicalOpportunity.CustomerId);
        Assert.True(historicalOpportunity.Customer.IsDeleted);

        var historicalActivity = await queryContext.Activities
            .IncludeCustomerForHistory()
            .SingleAsync(activity => activity.Id == activityId, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(customerId, historicalActivity.CustomerId);
        Assert.True(historicalActivity.Customer.IsDeleted);

        Assert.Equal(organizationId, historicalOpportunity.OrganizationId);
        Assert.Equal(organizationId, historicalActivity.OrganizationId);
    }

    private static ApplicationDbContext CreateContext(SqliteConnection connection)
    {
        var actorService = new TestCurrentActorService();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(new AuditSaveChangesInterceptor(actorService, new RequestAuditContext()))
            .Options;

        return new ApplicationDbContext(options, actorService);
    }

    private static void SetValue<TEntity, TValue>(
        ApplicationDbContext context,
        TEntity entity,
        string propertyName,
        TValue value) where TEntity : class
    {
        context.Entry(entity).Property<TValue>(propertyName).CurrentValue = value;
    }

    private sealed class TestCurrentActorService : ICurrentActorService
    {
        public OperationActorDTO GetRequiredActor() =>
            new(AuditActorTypesEnum.System, null);

        public IDisposable UseSystemActor() => throw new NotSupportedException();
        public IDisposable UseUserActor(Guid userId) => throw new NotSupportedException();

    }
}
