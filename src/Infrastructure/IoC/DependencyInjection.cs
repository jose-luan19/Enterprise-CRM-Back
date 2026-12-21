using Application.Interfaces.Context;
using Application.Interfaces.Services;
using Infrastructure.Auditing;
using Infrastructure.Authorization.Handlers;
using Infrastructure.Authorization.Policies;
using Infrastructure.Identity.Configuration;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Validation.AspNetCore;

namespace Infrastructure.IoC;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        #region Interceptor
        services.AddScoped<AuditSaveChangesInterceptor>();
        #endregion

        #region Context
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserContext, HttpContextCurrentUserContext>();
        services.AddScoped<RequestAuditContext>();
        services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
            {
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection"));
                options.UseOpenIddict<Guid>();
                options.AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>());
            });
        #endregion

        #region Authentication
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>( options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 6;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                options.SignIn.RequireConfirmedEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "__Host-EnterpriseCRM.Identity";

            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/";

            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
        });

        services.AddOpenIddictConfiguration(
                configuration,
                environment);

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme =
                OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;

            options.DefaultChallengeScheme =
                OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
        });

        #endregion

        #region Authorization
        services.AddAuthorization(OrganizationRolePolicies.Configure);
        #endregion

        #region Handlers
        services.AddScoped<IAuthorizationHandler, OrganizationRoleAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, OrganizationRoleGrantAuthorizationHandler>();
        #endregion

        #region Services
        services.AddScoped<IOrganizationOnboardingService, OrganizationOnboardingService>();
        services.AddScoped<ICurrentActorService, HttpContextCurrentActorService>();
        services.AddScoped<IAuthenticationService, IdentityAuthenticationService>();
        #endregion

        return services;
    }
}
