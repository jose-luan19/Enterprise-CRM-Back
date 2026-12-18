using Application.Interfaces;
using Infrastructure.Auditing;
using Infrastructure.Authorization.Handlers;
using Infrastructure.Authorization.Policies;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.IoC;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<RequestAuditContext>();
        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddScoped<IAuthorizationHandler, OrganizationRoleAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, OrganizationRoleGrantAuthorizationHandler>();
        services.AddScoped<ICurrentUserContext, HttpContextCurrentUserContext>();

        #region Services
        services.AddScoped<IOrganizationOnboardingService, OrganizationOnboardingService>();
        services.AddScoped<ICurrentActorService, HttpContextCurrentActorService>();
        #endregion

        #region Database
        services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
                options.UseSqlServer(
                        configuration.GetConnectionString("DefaultConnection"))
                    .AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>())
            );
        #endregion

        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.AddAuthorization(OrganizationRolePolicies.Configure);

        return services;
    }
}
