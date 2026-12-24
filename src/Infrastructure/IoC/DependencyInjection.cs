using System.Security.Claims;
using Application.Interfaces.Authentication;
using Application.Interfaces.Context;
using Application.Interfaces.Email;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Application.Interfaces.Store;
using Infrastructure.Auditing;
using Infrastructure.Authorization.Handlers;
using Infrastructure.Authorization.Policies;
using Infrastructure.Identity.Configuration;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication;
using Infrastructure.Identity.Services.Authentication.Email;
using Infrastructure.Identity.Services.Authentication.External;
using Infrastructure.Identity.Services.Authentication.External.Interfaces;
using Infrastructure.Identity.Services.Authentication.Registration;
using Infrastructure.Identity.Services.HttpContext;
using Infrastructure.Identity.Stores;
using Infrastructure.Options.Email;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Services.Email;
using Infrastructure.Services.Organizations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Validation.AspNetCore;
using IAuthenticationService = Application.Interfaces.Authentication.IAuthenticationService;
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
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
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

            options.Events.OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/connect") ||
                    context.Request.Path.StartsWithSegments("/authentication"))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                }

                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };

            options.Events.OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Path.StartsWithSegments("/connect") ||
                    context.Request.Path.StartsWithSegments("/authentication"))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                }

                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
        });

        services.AddOpenIddictConfiguration(
                configuration,
                environment);

        services.AddAuthentication(options =>
            {
                options.DefaultScheme = "Smart";
                options.DefaultAuthenticateScheme = "Smart";
                options.DefaultChallengeScheme = "Smart";
            })
            .AddPolicyScheme("Smart", "Identity Cookie or OpenIddict", options =>
            {
                options.ForwardDefaultSelector = context =>
                {
                    var authorizationHeader = context.Request.Headers.Authorization.ToString();

                    if (authorizationHeader.StartsWith(
                            "Bearer ",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
                    }

                    return IdentityConstants.ApplicationScheme;
                };
            }).AddGoogle("Google", options =>
            {
                options.ClientId =
                    configuration["Authentication:Google:ClientId"]!;

                options.ClientSecret =
                    configuration["Authentication:Google:ClientSecret"]!;

                options.SignInScheme = IdentityConstants.ExternalScheme;
                options.CallbackPath = "/signin-google";
                options.ClaimActions.MapJsonKey(
                    "email_verified",
                    "email_verified");
            })
            .AddOAuth("GitHub", options =>
            {
                options.Events.OnCreatingTicket = async context =>
                {
                    using var request = new HttpRequestMessage(
                        HttpMethod.Get,
                        context.Options.UserInformationEndpoint);
                    request.Headers.Authorization =
                        new System.Net.Http.Headers.AuthenticationHeaderValue(
                            "Bearer",
                            context.AccessToken);

                    request.Headers.Accept.ParseAdd("application/vnd.github+json");
                    request.Headers.UserAgent.ParseAdd("EnterpriseCRM");

                    using var response = await context.Backchannel.SendAsync(
                        request,
                        context.HttpContext.RequestAborted);

                    response.EnsureSuccessStatusCode();

                    using var user = System.Text.Json.JsonDocument.Parse(
                        await response.Content.ReadAsStringAsync(
                            context.HttpContext.RequestAborted));

                    context.RunClaimActions(user.RootElement);
                };

                options.ClientId =
                    configuration["Authentication:GitHub:ClientId"]!;

                options.ClientSecret =
                    configuration["Authentication:GitHub:ClientSecret"]!;

                options.SignInScheme = IdentityConstants.ExternalScheme;
                options.CallbackPath = "/signin-github";

                options.AuthorizationEndpoint =
                    "https://github.com/login/oauth/authorize";

                options.TokenEndpoint =
                    "https://github.com/login/oauth/access_token";

                options.UserInformationEndpoint =
                    "https://api.github.com/user";

                options.Scope.Add("read:user");
                options.Scope.Add("user:email");

                options.ClaimActions.MapJsonKey(
                    ClaimTypes.NameIdentifier,
                    "id");

                options.ClaimActions.MapJsonKey(
                    ClaimTypes.Name,
                    "name");

                options.ClaimActions.MapJsonKey(
                    ClaimTypes.Email,
                    "email");

                options.SaveTokens = true;
            });

        #endregion

        #region Authorization
        services.AddAuthorization(OrganizationRolePolicies.Configure);
        #endregion

        #region Repositories
        services.AddScoped<IUnitOfWork>(
            provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddScoped(typeof(IBaseRepository<>), typeof(BaseRepository<>));
        #endregion

        #region Handlers
        services.AddScoped<IAuthorizationHandler, OrganizationRoleAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, OrganizationRoleGrantAuthorizationHandler>();
        #endregion

        #region Services
        services.AddHttpClient("GitHub", client =>
        {
            client.BaseAddress = new Uri("https://api.github.com/");
            client.DefaultRequestHeaders.UserAgent.ParseAdd("EnterpriseCRM");
        });
        services.AddScoped<ICurrentActorService, HttpContextCurrentActorService>();
        services.AddScoped<IAuthenticationService, IdentityAuthenticationService>();
        services.AddScoped<IExternalAuthenticationService, ExternalAuthenticationService>();
        services.AddScoped<IUserRegistrationService, IdentityRegistrationService>();
        services.AddScoped<IRegistrationCompletionService, RegistrationCompletionService>();
        services.AddScoped<IExternalRegistrationStore, ExternalRegistrationStore>();
        services.AddScoped<IExternalProviderEmailService, ExternalProviderEmailService>();
        services.AddScoped<IExternalUserProvisioningService, ExternalUserProvisioningService>();
        services.AddScoped<IExternalRegistrationService, ExternalRegistrationService>();
        services.AddScoped<IOrganizationInvitationAcceptanceService, OrganizationInvitationAcceptanceService>();
        services.AddScoped<IEmailConfirmationService, EmailConfirmationService>();
        #endregion

        #region Cache
        services.AddDistributedMemoryCache();
        #endregion

        #region Email
        services.Configure<SmtpOptions>(configuration.GetSection("Smtp"));
        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        #endregion

        return services;
    }
}
