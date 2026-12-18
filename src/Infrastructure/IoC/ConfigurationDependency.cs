using Application.Interfaces;
using Infrastructure.Identity;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.IoC;

public static class ConfigurationDependency
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddHttpContextAccessor();

        #region Repositories
        services.AddScoped<IOrganizationMemberRepository, OrganizationMemberRepository>();
        #endregion

        #region Services
        services.AddScoped<ICurrentActorService, HttpContextCurrentActorService>();
        #endregion

        #region Database
        services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(
                    configuration.GetConnectionString("DefaultConnection")
                )
            );
        #endregion

        return services;
    }
}
