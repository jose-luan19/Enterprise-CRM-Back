using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Extensions;

public static class HistoricalQueryExtensions
{
    public static IQueryable<Opportunity> IncludeCustomerForHistory(
        this IQueryable<Opportunity> query)
    {
        return query
            .IgnoreQueryFilters(["CustomerSoftDelete"])
            .Include(opportunity => opportunity.Customer);
    }

    public static IQueryable<Activity> IncludeCustomerForHistory(
        this IQueryable<Activity> query)
    {
        return query
            .IgnoreQueryFilters(["CustomerSoftDelete", "ActivityCustomerSoftDelete"])
            .Include(activity => activity.Customer);
    }
}
