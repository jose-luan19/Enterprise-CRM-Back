using Infrastructure.Identity.Models;
using Infrastructure.Persistence.Conventions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Infrastructure.Persistence.Context;

public partial class ApplicationDbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        DatabaseConventions.Apply(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        modelBuilder.Entity<ApplicationUser>()
            .ToTable("AspNetUsers", "identity");

        modelBuilder.Entity<IdentityRole<Guid>>()
            .ToTable("AspNetRoles", "identity");

        modelBuilder.Entity<IdentityUserRole<Guid>>()
            .ToTable("AspNetUserRoles", "identity");

        modelBuilder.Entity<IdentityUserClaim<Guid>>()
            .ToTable("AspNetUserClaims", "identity");

        modelBuilder.Entity<IdentityUserLogin<Guid>>()
            .ToTable("AspNetUserLogins", "identity");

        modelBuilder.Entity<IdentityRoleClaim<Guid>>()
            .ToTable("AspNetRoleClaims", "identity");

        modelBuilder.Entity<IdentityUserToken<Guid>>()
            .ToTable("AspNetUserTokens", "identity");

        modelBuilder.Entity<OpenIddictEntityFrameworkCoreApplication<Guid>>()
            .ToTable("OpenIddictApplications", "identity");

        modelBuilder.Entity<OpenIddictEntityFrameworkCoreAuthorization<Guid>>()
            .ToTable("OpenIddictAuthorizations", "identity");

        modelBuilder.Entity<OpenIddictEntityFrameworkCoreScope<Guid>>()
            .ToTable("OpenIddictScopes", "identity");

        modelBuilder.Entity<OpenIddictEntityFrameworkCoreToken<Guid>>()
            .ToTable("OpenIddictTokens", "identity");
    }
}
