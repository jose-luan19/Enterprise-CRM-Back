using Application.Interfaces.Context;
using Application.Models.User;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Extensions;
using Microsoft.EntityFrameworkCore;

namespace IntegrationTests;

public class SqlServerHistoricalQueryTranslationTests
{
    [Fact]
    public void HistoricalInclude_DisablesOnlyCustomerSoftDeleteFilter_InSqlServerSql()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=QueryTranslationOnly;User Id=test;Password=test;TrustServerCertificate=True")
            .Options;
        using var context = new ApplicationDbContext(options, new TestActorService());

        var normalSql = context.Opportunities
            .Include(opportunity => opportunity.Customer)
            .ToQueryString();
        var historicalSql = context.Opportunities
            .IncludeCustomerForHistory()
            .ToQueryString();

        Assert.Contains("INNER JOIN", normalSql);
        Assert.Contains("[c].[IsDeleted] = CAST(0 AS bit)", normalSql);
        Assert.Contains("INNER JOIN [crm].[Customers]", historicalSql);
        Assert.Contains("[o].[IsDeleted] = CAST(0 AS bit)", historicalSql);
        Assert.DoesNotContain("[c].[IsDeleted] = CAST(0 AS bit)", historicalSql);
    }

    private sealed class TestActorService : ICurrentActorService
    {
        public OperationActorDTO GetRequiredActor() =>
            new(AuditActorTypesEnum.System, null);

        public IDisposable UseSystemActor() => throw new NotSupportedException();
        public IDisposable UseUserActor(Guid userId) => throw new NotSupportedException();

    }
}
