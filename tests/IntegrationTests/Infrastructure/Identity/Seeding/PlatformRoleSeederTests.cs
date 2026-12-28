using Infrastructure.Identity.Models;
using Infrastructure.Identity.Seeding;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests.Infrastructure.Identity.Seeding;

public sealed class PlatformRoleSeederTests
{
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
}
