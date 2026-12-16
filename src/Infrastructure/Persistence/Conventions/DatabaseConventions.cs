using Domain.Entities;
using Microsoft.EntityFrameworkCore;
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
}
