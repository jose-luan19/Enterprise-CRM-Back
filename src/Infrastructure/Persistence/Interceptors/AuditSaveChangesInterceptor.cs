using System.Text.Json;
using Application.Interfaces;
using Domain.Entities;
using Domain.Entities.AbstractEntities;
using Domain.Enums;
using Domain.Interfaces;
using Infrastructure.Auditing;
using Infrastructure.Identity.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Persistence.Interceptors;

public sealed class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentActorService _currentActorService;
    private readonly RequestAuditContext _requestAuditContext;

    public AuditSaveChangesInterceptor(
        ICurrentActorService currentActorService,
        RequestAuditContext requestAuditContext)
    {
        _currentActorService = currentActorService;
        _requestAuditContext = requestAuditContext;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        AddAuditEntries(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        AddAuditEntries(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void AddAuditEntries(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        context.ChangeTracker.DetectChanges();
        var auditCandidates = context.ChangeTracker.Entries()
            .Where(entry => entry.Entity is BaseEntity and not AuditLog and not RefreshToken)
            .Select(CreateCandidate)
            .Where(candidate => candidate is not null)
            .Select(candidate => candidate!)
            .ToList();

        if (auditCandidates.Count == 0)
        {
            return;
        }

        var actor = _currentActorService.GetRequiredActor();
        foreach (var candidate in auditCandidates)
        {
            var alreadyPending = context.ChangeTracker.Entries<AuditLog>()
                .Any(entry => entry.State == EntityState.Added &&
                              entry.Entity.OrganizationId == candidate.OrganizationId &&
                              entry.Entity.EntityName == candidate.EntityName &&
                              entry.Entity.EntityId == candidate.EntityId &&
                              entry.Entity.Action == candidate.Action &&
                              entry.Entity.CorrelationId == _requestAuditContext.CorrelationId);
            if (alreadyPending)
            {
                continue;
            }

            context.Set<AuditLog>().Add(new AuditLog(
                candidate.OrganizationId,
                actor.UserId,
                actor.Type,
                candidate.EntityName,
                candidate.EntityId,
                candidate.Action,
                candidate.OldValues,
                candidate.NewValues,
                _requestAuditContext.CorrelationId));
        }
    }

    private static AuditCandidate? CreateCandidate(EntityEntry entry)
    {
        if (entry.State is not EntityState.Added and not EntityState.Modified and not EntityState.Deleted)
        {
            return null;
        }

        var changedProperties = entry.Properties
            .Where(property => !IsSensitive(property.Metadata.Name))
            .Where(property => entry.State != EntityState.Modified ||
                               property.IsModified && !Equals(property.OriginalValue, property.CurrentValue))
            .ToList();

        if (entry.State == EntityState.Modified && changedProperties.Count == 0)
        {
            return null;
        }

        var entity = (BaseEntity)entry.Entity;
        var action = GetAction(entry);
        var oldValues = entry.State == EntityState.Added
            ? null
            : SerializeValues(changedProperties, useOriginalValues: true);
        var newValues = entry.State == EntityState.Deleted
            ? null
            : SerializeValues(changedProperties, useOriginalValues: false);

        return new AuditCandidate(
            GetOrganizationId(entry),
            entry.Metadata.ClrType.Name,
            entity.Id,
            action,
            oldValues,
            newValues);
    }

    private static Guid GetOrganizationId(EntityEntry entry)
    {
        if (entry.Entity is Organization organization)
        {
            return organization.Id;
        }

        var organizationIdProperty = entry.Metadata.FindProperty("OrganizationId");
        var organizationId = organizationIdProperty is null
            ? null
            : entry.Property(organizationIdProperty.Name).CurrentValue;

        if (organizationId is Guid id && id != Guid.Empty)
        {
            return id;
        }

        throw new InvalidOperationException(
            $"Entity '{entry.Metadata.ClrType.Name}' cannot be audited because it has no valid organization ID mapping.");
    }

    private static string GetAction(EntityEntry entry)
    {
        if (entry.State == EntityState.Added)
        {
            return "Created";
        }

        if (entry.State == EntityState.Deleted)
        {
            return "Deleted";
        }

        if (entry.Entity is ISoftDeletable)
        {
            var wasDeleted = Equals(entry.Property(nameof(ISoftDeletable.IsDeleted)).OriginalValue, true);
            var isDeleted = Equals(entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue, true);
            if (!wasDeleted && isDeleted)
            {
                return "SoftDeleted";
            }

            if (wasDeleted && !isDeleted)
            {
                return "Restored";
            }
        }

        return "Updated";
    }

    private static string? SerializeValues(
        IReadOnlyCollection<PropertyEntry> properties,
        bool useOriginalValues)
    {
        if (properties.Count == 0)
        {
            return null;
        }

        var values = properties.ToDictionary(
            property => property.Metadata.Name,
            property => useOriginalValues ? property.OriginalValue : property.CurrentValue);
        return JsonSerializer.Serialize(values);
    }

    private static bool IsSensitive(string propertyName) =>
        propertyName.Contains("password", StringComparison.OrdinalIgnoreCase) ||
        propertyName.Contains("token", StringComparison.OrdinalIgnoreCase) ||
        propertyName.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
        propertyName.Contains("credential", StringComparison.OrdinalIgnoreCase);

    private sealed record AuditCandidate(
        Guid OrganizationId,
        string EntityName,
        Guid EntityId,
        string Action,
        string? OldValues,
        string? NewValues);
}
