using Application.Interfaces.Services;
using Application.Models.User;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using CrmTask = Domain.Entities.Task;

namespace IntegrationTests;

public class UserForeignKeyModelTests
{
    [Fact]
    public void AllCrmUserReferences_HaveRequiredForeignKeyAndRestrictDeleteBehavior()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var context = new ApplicationDbContext(options, new TestActorService());

        var expected = new Dictionary<string, (bool IsRequired, DeleteBehavior DeleteBehavior)>
        {
            [$"{nameof(OrganizationMember)}.UserId"] = (true, DeleteBehavior.Restrict),
            [$"{nameof(AuditLog)}.UserId"] = (false, DeleteBehavior.Restrict),
            [$"{nameof(Customer)}.CreatedByUserId"] = (true, DeleteBehavior.Restrict),
            [$"{nameof(Customer)}.DeletedByUserId"] = (false, DeleteBehavior.Restrict),
            [$"{nameof(Opportunity)}.AssignedToUserId"] = (false, DeleteBehavior.Restrict),
            [$"{nameof(Opportunity)}.DeletedByUserId"] = (false, DeleteBehavior.Restrict),
            [$"{typeof(CrmTask).Name}.AssignedToUserId"] = (false, DeleteBehavior.Restrict),
            [$"{typeof(CrmTask).Name}.DeletedByUserId"] = (false, DeleteBehavior.Restrict),
            [$"{nameof(Activity)}.UserId"] = (true, DeleteBehavior.Restrict),
            [$"{nameof(RefreshToken)}.UserId"] = (true, DeleteBehavior.Cascade),
            [$"{nameof(OrganizationInvitation)}.CreatedByUserId"] = (true, DeleteBehavior.Restrict)
        };

        var userForeignKeys = context.Model.GetEntityTypes()
            .SelectMany(entityType => entityType.GetForeignKeys())
            .Where(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(ApplicationUser))
            .Where(foreignKey => expected.ContainsKey(
                $"{foreignKey.DeclaringEntityType.ClrType.Name}.{foreignKey.Properties.Single().Name}"))
            .ToDictionary(
                foreignKey => $"{foreignKey.DeclaringEntityType.ClrType.Name}.{foreignKey.Properties.Single().Name}");

        Assert.Equal(expected.Keys.Order(), userForeignKeys.Keys.Order());

        foreach (var (key, isRequired) in expected)
        {
            Assert.Equal(isRequired.DeleteBehavior, userForeignKeys[key].DeleteBehavior);
            Assert.Equal(isRequired.IsRequired, userForeignKeys[key].IsRequired);
        }
    }

    [Fact]
    public void IdentityTables_AreMappedToIdentitySchema()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var context = new ApplicationDbContext(options, new TestActorService());

        var expectedTables = new Dictionary<Type, string>
        {
            [typeof(ApplicationUser)] = "AspNetUsers",
            [typeof(IdentityRole<Guid>)] = "AspNetRoles",
            [typeof(IdentityUserRole<Guid>)] = "AspNetUserRoles",
            [typeof(IdentityUserClaim<Guid>)] = "AspNetUserClaims",
            [typeof(IdentityUserLogin<Guid>)] = "AspNetUserLogins",
            [typeof(IdentityRoleClaim<Guid>)] = "AspNetRoleClaims",
            [typeof(IdentityUserToken<Guid>)] = "AspNetUserTokens",
            [typeof(RefreshToken)] = "RefreshTokens"
        };

        foreach (var (entityType, expectedTable) in expectedTables)
        {
            var metadata = context.Model.FindEntityType(entityType)!;
            Assert.Equal(expectedTable, metadata.GetTableName());
            Assert.Equal("identity", metadata.GetSchema());
        }
    }

    [Fact]
    public void AuditActorConstraint_AndOrganizationMemberUniqueIndex_AreConfigured()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var context = new ApplicationDbContext(options, new TestActorService());

        var designTimeModel = context.GetService<IDesignTimeModel>().Model;
        var auditLogType = designTimeModel.FindEntityType(typeof(AuditLog))!;
        var checkConstraint = auditLogType.GetCheckConstraints()
            .Single(constraint => constraint.Name == "CK_AuditLogs_ActorType_UserId");

        Assert.Contains("ActorType] = 1", checkConstraint.Sql);
        Assert.Contains("UserId] IS NOT NULL", checkConstraint.Sql);
        Assert.Contains("ActorType] = 2", checkConstraint.Sql);
        Assert.Contains("UserId] IS NULL", checkConstraint.Sql);

        var memberType = context.Model.FindEntityType(typeof(OrganizationMember))!;
        var uniqueIndex = memberType.GetIndexes().Single(index => index.IsUnique &&
            index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(OrganizationMember.OrganizationId), nameof(OrganizationMember.UserId)]));

        Assert.Equal(
            [nameof(OrganizationMember.OrganizationId), nameof(OrganizationMember.UserId)],
            uniqueIndex.Properties.Select(property => property.Name));
    }

    private sealed class TestActorService : ICurrentActorService
    {
        public OperationActorDTO GetRequiredActor() => new(AuditActorTypesEnum.System, null);

        public IDisposable UseSystemActor() => throw new NotSupportedException();
    }
}
