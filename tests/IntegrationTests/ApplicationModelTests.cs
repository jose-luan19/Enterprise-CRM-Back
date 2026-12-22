using System.Security.Claims;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Authorization.Handlers;
using Infrastructure.Authorization.Policies;
using Infrastructure.Authorization.Requirements;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Seeding;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using CrmTask = Domain.Entities.Task;
using Task = System.Threading.Tasks.Task;

namespace IntegrationTests;

public sealed class ApplicationModelTests
{
    [Fact]
    public void OrganizationRoles_HaveDeterministicSeedAndUniqueCodeIndex()
    {
        using var context = CreateContext();
        var designTimeModel = context.GetService<IDesignTimeModel>().Model;
        var roleType = designTimeModel.FindEntityType(typeof(OrganizationRole))!;
        var seedData = roleType.GetSeedData()
            .OrderBy(row => (OrganizationRoleTypeEnum)row[nameof(OrganizationRole.Id)]!)
            .ToArray();

        Assert.Equal("OrganizationRoles", roleType.GetTableName());
        Assert.Equal("crm", roleType.GetSchema());
        Assert.Equal(typeof(OrganizationRoleTypeEnum), roleType.FindProperty(nameof(OrganizationRole.Id))!.ClrType);
        Assert.Equal("INTEGER", roleType.FindProperty(nameof(OrganizationRole.Id))!.GetRelationalTypeMapping().StoreType);
        Assert.Equal(5, seedData.Length);
        Assert.Equal(
            [OrganizationRoleTypeEnum.Owner, OrganizationRoleTypeEnum.Admin, OrganizationRoleTypeEnum.Manager,
                OrganizationRoleTypeEnum.Sales, OrganizationRoleTypeEnum.Viewer],
            seedData.Select(row => (OrganizationRoleTypeEnum)row[nameof(OrganizationRole.Id)]!));
        Assert.Equal(
            [OrganizationRoleCodes.Owner, OrganizationRoleCodes.Admin, OrganizationRoleCodes.Manager,
                OrganizationRoleCodes.Sales, OrganizationRoleCodes.Viewer],
            seedData.Select(row => (string)row[nameof(OrganizationRole.Code)]!));
        Assert.All(seedData, row =>
        {
            Assert.True((bool)row[nameof(OrganizationRole.IsSystem)]!);
            Assert.True((bool)row[nameof(OrganizationRole.IsActive)]!);
            Assert.False(string.IsNullOrWhiteSpace((string)row[nameof(OrganizationRole.Description)]!));
        });

        var codeIndex = Assert.Single(roleType.GetIndexes(), index =>
            index.IsUnique && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(OrganizationRole.Code)]));
        Assert.Equal("UX_OrganizationRoles_Code", codeIndex.GetDatabaseName());
    }

    [Fact]
    public void OrganizationAndUser_ConstraintsAreExplicitAndUnique()
    {
        using var context = CreateContext();
        var organizationType = context.Model.FindEntityType(typeof(Organization))!;
        var userType = context.Model.FindEntityType(typeof(ApplicationUser))!;
        var refreshTokenType = context.Model.FindEntityType(typeof(RefreshToken))!;

        Assert.False(organizationType.FindProperty(nameof(Organization.Name))!.IsNullable);
        Assert.False(organizationType.FindProperty(nameof(Organization.Document))!.IsNullable);
        Assert.True(organizationType.FindProperty(nameof(Organization.Slug))!.IsNullable);
        Assert.Equal(200, organizationType.FindProperty(nameof(Organization.Name))!.GetMaxLength());
        Assert.Equal(32, organizationType.FindProperty(nameof(Organization.Document))!.GetMaxLength());
        Assert.Contains(organizationType.GetIndexes(), index => index.IsUnique &&
            index.Properties.Select(property => property.Name).SequenceEqual([nameof(Organization.Document)]));
        Assert.Contains(organizationType.GetIndexes(), index => index.IsUnique &&
            index.GetFilter() == "[Slug] IS NOT NULL" &&
            index.Properties.Select(property => property.Name).SequenceEqual([nameof(Organization.Slug)]));
        Assert.Equal(100, userType.FindProperty(nameof(ApplicationUser.FirstName))!.GetMaxLength());
        Assert.Equal(100, userType.FindProperty(nameof(ApplicationUser.LastName))!.GetMaxLength());
        Assert.Contains(refreshTokenType.GetIndexes(), index => index.IsUnique &&
            index.Properties.Select(property => property.Name).SequenceEqual([nameof(RefreshToken.TokenHash)]));
        Assert.Empty(context.Model.FindEntityType(typeof(OrganizationRole))!.GetDeclaredQueryFilters());
    }

    [Fact]
    public void OrganizationMember_HasRequiredOrganizationRoleUserAndOrganizationForeignKeys()
    {
        using var context = CreateContext();
        var memberType = context.Model.FindEntityType(typeof(OrganizationMember))!;

        Assert.Equal(typeof(OrganizationRoleTypeEnum),
            context.Model.FindEntityType(typeof(OrganizationRole))!.FindPrimaryKey()!.Properties.Single().ClrType);
        Assert.Equal(typeof(OrganizationRoleTypeEnum),
            memberType.FindProperty(nameof(OrganizationMember.OrganizationRoleId))!.ClrType);
        Assert.Equal("INTEGER", memberType.FindProperty(nameof(OrganizationMember.OrganizationRoleId))!
            .GetRelationalTypeMapping().StoreType);
        AssertForeignKey(memberType, nameof(OrganizationMember.OrganizationRoleId), typeof(OrganizationRole), true);
        AssertForeignKey(memberType, nameof(OrganizationMember.UserId), typeof(ApplicationUser), true);
        AssertForeignKey(memberType, nameof(OrganizationMember.OrganizationId), typeof(Organization), true);
        Assert.Contains(memberType.GetIndexes(), index => index.IsUnique &&
            index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(OrganizationMember.OrganizationId), nameof(OrganizationMember.UserId)]));
    }

    [Fact]
    public void DomainTables_AreMappedToCrmSchema_AndTenantRelationshipsUseCompositeKeys()
    {
        using var context = CreateContext();
        var entityTypes = new[]
        {
            typeof(Organization), typeof(OrganizationMember), typeof(OrganizationRole),
            typeof(OrganizationInvitation), typeof(Customer), typeof(Opportunity),
            typeof(PipelineStage), typeof(CrmTask), typeof(Activity), typeof(AuditLog)
        };

        foreach (var clrType in entityTypes)
        {
            Assert.Equal("crm", context.Model.FindEntityType(clrType)!.GetSchema());
        }

        AssertCompositeForeignKey<Opportunity, Customer>(context, DeleteBehavior.ClientNoAction,
            nameof(Opportunity.OrganizationId), nameof(Opportunity.CustomerId));
        AssertCompositeForeignKey<Opportunity, PipelineStage>(context, nameof(Opportunity.OrganizationId), nameof(Opportunity.PipelineStageId));
        AssertCompositeForeignKey<CrmTask, Customer>(context, nameof(CrmTask.OrganizationId), nameof(CrmTask.RelatedCustomerId));
        AssertCompositeForeignKey<CrmTask, Opportunity>(context, nameof(CrmTask.OrganizationId), nameof(CrmTask.RelatedOpportunityId));
        AssertCompositeForeignKey<Activity, Customer>(context, DeleteBehavior.ClientNoAction,
            nameof(Activity.OrganizationId), nameof(Activity.CustomerId));
        AssertCompositeForeignKey<Activity, Opportunity>(context, nameof(Activity.OrganizationId), nameof(Activity.OpportunityId));
    }

    [Fact]
    public void Invitation_HasCreatorRoleOrganizationAndPendingEmailConstraints()
    {
        using var context = CreateContext();
        var invitationType = context.Model.FindEntityType(typeof(OrganizationInvitation))!;

        Assert.Equal(typeof(OrganizationRoleTypeEnum),
            invitationType.FindProperty(nameof(OrganizationInvitation.OrganizationRoleId))!.ClrType);
        Assert.Equal("INTEGER", invitationType.FindProperty(nameof(OrganizationInvitation.OrganizationRoleId))!
            .GetRelationalTypeMapping().StoreType);
        AssertForeignKey(invitationType, nameof(OrganizationInvitation.OrganizationId), typeof(Organization), true);
        AssertForeignKey(invitationType, nameof(OrganizationInvitation.CreatedByUserId), typeof(ApplicationUser), true);
        AssertForeignKey(invitationType, nameof(OrganizationInvitation.OrganizationRoleId), typeof(OrganizationRole), true);
        Assert.Contains(invitationType.GetIndexes(), index => index.IsUnique &&
            index.GetFilter() == "[Status] = 1" &&
            index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(OrganizationInvitation.OrganizationId), nameof(OrganizationInvitation.NormalizedEmail)]));
        Assert.False(invitationType.FindProperty(nameof(OrganizationInvitation.NormalizedEmail))!.IsNullable);
        Assert.False(invitationType.FindProperty(nameof(OrganizationInvitation.TokenHash))!.IsNullable);
        Assert.True(invitationType.FindProperty(nameof(OrganizationInvitation.AcceptedAt))!.IsNullable);
    }

    [Fact]
    public void Model_UsesExpectedRequiredOptionalFieldsAndDeleteBehaviors()
    {
        using var context = CreateContext();
        var activityType = context.Model.FindEntityType(typeof(Activity))!;
        var opportunityType = context.Model.FindEntityType(typeof(Opportunity))!;
        var refreshTokenType = context.Model.FindEntityType(typeof(RefreshToken))!;
        var auditLogType = context.Model.FindEntityType(typeof(AuditLog))!;

        Assert.False(activityType.FindProperty(nameof(Activity.UserId))!.IsNullable);
        Assert.True(opportunityType.FindProperty(nameof(Opportunity.AssignedToUserId))!.IsNullable);
        Assert.True(opportunityType.FindProperty(nameof(Opportunity.ExpectedClosingDate))!.IsNullable);
        Assert.Equal(18, opportunityType.FindProperty(nameof(Opportunity.Amount))!.GetPrecision());
        Assert.Equal(2, opportunityType.FindProperty(nameof(Opportunity.Amount))!.GetScale());
        Assert.NotNull(activityType.FindProperty(nameof(Activity.OccurredAt))!.GetValueConverter());
        Assert.Equal(DeleteBehavior.Cascade, Assert.Single(refreshTokenType.GetForeignKeys()).DeleteBehavior);
        Assert.All(auditLogType.GetForeignKeys(), foreignKey => Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior));
        Assert.NotEmpty(context.Model.FindEntityType(typeof(Customer))!.GetDeclaredQueryFilters());
    }

    [Fact]
    public async Task OpportunityCannotReferenceACustomerFromAnotherOrganization()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(cancellationToken: TestContext.Current.CancellationToken);

        var customerOrganization = CreateOrganization(context, "Customer Organization", "ORG-CUSTOMER");
        var opportunityOrganization = CreateOrganization(context, "Opportunity Organization", "ORG-OPPORTUNITY");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Tenant",
            LastName = "Test"
        };
        var customer = new Customer(
            customerOrganization.Id, "Customer", "C-001", "customer@example.com", "555",
            user.Id, CustomerTypesEnum.Company, CustomerStatusEnum.Active);
        var stage = new PipelineStage();
        context.Entry(stage).Property(nameof(PipelineStage.OrganizationId)).CurrentValue = opportunityOrganization.Id;
        context.Entry(stage).Property(nameof(PipelineStage.Name)).CurrentValue = "Open";
        context.Entry(stage).Property(nameof(PipelineStage.DisplayOrder)).CurrentValue = 1;
        context.AddRange(user, customer, stage);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        var crossTenantOpportunity = new Opportunity(
            opportunityOrganization.Id, customer.Id, stage.Id, "Invalid cross-tenant deal", "USD",
            OpportunityStatusEnum.Open);
        context.Opportunities.Add(crossTenantOpportunity);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task OrganizationAuthorization_RequiresAnActiveMembershipAndMatchingRole()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken: TestContext.Current.CancellationToken);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync(cancellationToken: TestContext.Current.CancellationToken);

        var organization = new Organization("Example", "EXAMPLE-001", null);
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FirstName = "Example",
            LastName = "User"
        };
        var member = new OrganizationMember(
            organization.Id, user.Id, OrganizationRoleTypeEnum.Viewer, DateTime.UtcNow);
        context.AddRange(organization, user, member);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationIdRouteValue] = organization.Id.ToString();
        httpContext.Request.RouteValues[OrganizationRolePolicies.OrganizationRoleIdRouteValue] =
            OrganizationRoleTypeEnum.Sales.ToString();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "Test"));
        var handler = new OrganizationRoleAuthorizationHandler(
            context,
            new HttpContextAccessor { HttpContext = httpContext });
        var requirement = new OrganizationRoleRequirement(OrganizationRoleCodes.Viewer);
        var authorizationContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);

        await handler.HandleAsync(authorizationContext);

        Assert.True(authorizationContext.HasSucceeded);

        var grantHandler = new OrganizationRoleGrantAuthorizationHandler(
            context,
            new HttpContextAccessor { HttpContext = httpContext });
        var grantRequirement = new OrganizationRoleGrantRequirement();
        var viewerGrantContext = new AuthorizationHandlerContext([grantRequirement], httpContext.User, null);
        await grantHandler.HandleAsync(viewerGrantContext);
        Assert.False(viewerGrantContext.HasSucceeded);

        member.ChangeRole(OrganizationRoleTypeEnum.Admin);
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var adminGrantContext = new AuthorizationHandlerContext([grantRequirement], httpContext.User, null);
        await grantHandler.HandleAsync(adminGrantContext);
        Assert.True(adminGrantContext.HasSucceeded);

        member.Suspend();
        await context.SaveChangesAsync(cancellationToken: TestContext.Current.CancellationToken);
        var suspendedContext = new AuthorizationHandlerContext([requirement], httpContext.User, null);
        await handler.HandleAsync(suspendedContext);
        Assert.False(suspendedContext.HasSucceeded);
    }

    [Fact]
    public async Task PlatformAdminRoleSeeder_IsIdempotentAndDoesNotAssignTheRole()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(cancellationToken: TestContext.Current.CancellationToken);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.EnsureCreatedAsync(cancellationToken: TestContext.Current.CancellationToken);

        await PlatformRoleSeeder.SeedAsync(scope.ServiceProvider);
        await PlatformRoleSeeder.SeedAsync(scope.ServiceProvider);

        Assert.Equal(1, await context.Set<IdentityRole<Guid>>().CountAsync(role =>
            role.Name == PlatformRoleNames.PlatformAdmin, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(await context.Set<IdentityUserRole<Guid>>().ToListAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    private static Organization CreateOrganization(
        ApplicationDbContext context,
        string name,
        string document)
    {
        var organization = new Organization(name, document, null);
        context.Add(organization);
        return organization;
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static void AssertForeignKey(
        IEntityType entityType,
        string propertyName,
        Type principalType,
        bool isRequired)
    {
        var foreignKey = Assert.Single(entityType.GetForeignKeys(), candidate =>
            candidate.Properties.Select(property => property.Name).SequenceEqual([propertyName]) &&
            candidate.PrincipalEntityType.ClrType == principalType);
        Assert.Equal(isRequired, foreignKey.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
    }

    private static void AssertCompositeForeignKey<TDependent, TPrincipal>(
        ApplicationDbContext context,
        params string[] foreignKeyPropertyNames) =>
        AssertCompositeForeignKey<TDependent, TPrincipal>(context, DeleteBehavior.Restrict, foreignKeyPropertyNames);

    private static void AssertCompositeForeignKey<TDependent, TPrincipal>(
        ApplicationDbContext context,
        DeleteBehavior deleteBehavior,
        params string[] foreignKeyPropertyNames)
    {
        var entityType = context.Model.FindEntityType(typeof(TDependent))!;
        var foreignKey = Assert.Single(entityType.GetForeignKeys(), candidate =>
            candidate.PrincipalEntityType.ClrType == typeof(TPrincipal) &&
            candidate.Properties.Select(property => property.Name).SequenceEqual(foreignKeyPropertyNames));
        Assert.Equal(deleteBehavior, foreignKey.DeleteBehavior);
    }
}
