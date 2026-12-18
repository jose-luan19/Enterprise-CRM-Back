using System.Security.AccessControl;
using Application.Interfaces;
using Domain.Entities;
using Domain.Entities.AbstractEntities;
using Domain.Interfaces;
using Infrastructure.Identity;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TaskEntity = Domain.Entities.Task;

namespace Infrastructure.Persistence.Conventions;

public static class DatabaseConventions
{

    private static readonly ValueConverter<DateTime, DateTime> UtcConverter =
        new(
            value => value.Kind == DateTimeKind.Utc
                ? value
                : value.Kind == DateTimeKind.Local
                    ? value.ToUniversalTime()
                    : DateTime.SpecifyKind(value, DateTimeKind.Utc),
            value => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        );

    private static readonly ValueConverter<DateTime?, DateTime?> NullableUtcConverter =
        new(
            value => value.HasValue
                ? value.Value.Kind == DateTimeKind.Utc
                    ? value.Value
                    : value.Value.Kind == DateTimeKind.Local
                        ? value.Value.ToUniversalTime()
                        : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                : value,
            value => value.HasValue
                ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                : value
        );

    public static void Apply(ModelBuilder builder)
    {
        builder.HasDefaultSchema("crm");

        foreach (var property in builder.Model
                     .GetEntityTypes()
                     .SelectMany(entityType => entityType.GetProperties()))
        {
            if (property.ClrType == typeof(decimal) ||
                property.ClrType == typeof(decimal?))
            {
                property.SetPrecision(18);
                property.SetScale(2);
            }

            if (property.ClrType == typeof(DateTime))
            {
                property.SetValueConverter(UtcConverter);
            }
            else if (property.ClrType == typeof(DateTime?))
            {
                property.SetValueConverter(NullableUtcConverter);
            }
        }

        builder.Entity<Customer>()
            .HasQueryFilter("CustomerSoftDelete", customer => !customer.IsDeleted);

        builder.Entity<Opportunity>()
            .HasQueryFilter("OpportunitySoftDelete", opportunity => !opportunity.IsDeleted);

        builder.Entity<TaskEntity>()
            .HasQueryFilter("TaskSoftDelete", task => !task.IsDeleted);
    }

    public static void PrepareDeleteOperations(ICurrentActorService? currentActorService, ApplicationDbContext context)
    {
        var modifiedAuditLog = context.ChangeTracker.Entries<AuditLog>()
            .FirstOrDefault(entry => entry.State == EntityState.Modified);

        if (modifiedAuditLog is not null)
        {
            throw new InvalidOperationException(
                "Audit log records cannot be modified by normal application operations.");
        }

        var deletedEntries = context.ChangeTracker.Entries()
            .Where(entry => entry.State == EntityState.Deleted)
            .ToList();

        foreach (var entry in deletedEntries)
        {
            if (entry.Entity is ISoftDeletable softDeletable)
            {
                if (currentActorService is null)
                {
                    throw new InvalidOperationException(
                        "An actor service is required to audit soft deletions.");
                }
                var actor = currentActorService.GetRequiredActor();
                var organizationId = GetOrganizationId(entry.Entity);

                softDeletable.SoftDelete(actor.UserId);
                entry.State = EntityState.Modified;
                context.AuditLogs.Add(new AuditLog(
                    organizationId,
                    actor.UserId,
                    actor.Type,
                    entry.Entity.GetType().Name,
                    GetEntityId(entry.Entity),
                    "SoftDeleted"));
            }
            else if (entry.Entity is RefreshToken)
            {
                continue;
            }
            else
            {
                throw new InvalidOperationException(
                    $"Physical deletion of '{entry.Entity.GetType().Name}' is not allowed by the application deletion policy.");
            }
        }

        var restoredEntries = context.ChangeTracker.Entries()
            .Where(entry => entry.State == EntityState.Modified &&
                            entry.Entity is ISoftDeletable &&
                            Equals(entry.Property(nameof(ISoftDeletable.IsDeleted)).OriginalValue, true) &&
                            Equals(entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue, false))
            .ToList();

        foreach (var entry in restoredEntries)
        {
            var entityName = entry.Entity.GetType().Name;
            var entityId = GetEntityId(entry.Entity);
            var restoreAuditAlreadyPending = context.ChangeTracker.Entries<AuditLog>()
                .Any(auditEntry => auditEntry.State == EntityState.Added &&
                                   auditEntry.Entity.Action == "Restored" &&
                                   auditEntry.Entity.EntityName == entityName &&
                                   auditEntry.Entity.EntityId == entityId);
            if (restoreAuditAlreadyPending)
            {
                continue;
            }

            if (currentActorService is null)
            {
                throw new InvalidOperationException(
                    "An actor service is required to audit soft-deleted entity restorations.");
            }

            var actor = currentActorService.GetRequiredActor();
            context.AuditLogs.Add(new AuditLog(
                GetOrganizationId(entry.Entity),
                actor.UserId,
                actor.Type,
                entityName,
                entityId,
                "Restored"));
        }
    }

    private static Guid GetOrganizationId(object entity)
    {
        return entity switch
        {
            Customer customer => customer.OrganizationId,
            Opportunity opportunity => opportunity.OrganizationId,
            Domain.Entities.Task task => task.OrganizationId,
            _ => throw new InvalidOperationException(
                $"Soft-deletable entity '{entity.GetType().Name}' has no organization audit mapping.")
        };
    }

    private static Guid GetEntityId(object entity)
    {
        return entity is BaseEntity baseEntity
            ? baseEntity.Id
            : throw new InvalidOperationException(
                $"Soft-deletable entity '{entity.GetType().Name}' has no base entity identifier.");
    }

}
