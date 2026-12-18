using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.Identity.Seeding;

public static class PlatformRoleSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (await roleManager.RoleExistsAsync(PlatformRoleNames.PlatformAdmin))
        {
            return;
        }

        var role = new IdentityRole<Guid>(PlatformRoleNames.PlatformAdmin)
        {
            Id = Guid.NewGuid()
        };
        var result = await roleManager.CreateAsync(role);
        if (result.Succeeded)
        {
            return;
        }

        if (await roleManager.RoleExistsAsync(PlatformRoleNames.PlatformAdmin))
        {
            return;
        }

        var errors = string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
        throw new InvalidOperationException($"Failed to seed the PlatformAdmin role. {errors}");
    }
}
