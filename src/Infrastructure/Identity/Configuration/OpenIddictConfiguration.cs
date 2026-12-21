using Infrastructure.Persistence.Context;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Abstractions;

namespace Infrastructure.Identity.Configuration;

public static class OpenIddictConfiguration
{
    public static IServiceCollection AddOpenIddictConfiguration(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var issuer = configuration["OpenIddict:Issuer"];

        if (!Uri.TryCreate(issuer, UriKind.Absolute, out var issuerUri) ||
            issuerUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "OpenIddict:Issuer must be a valid HTTPS URL.");
        }

        services.AddOpenIddict()

            .AddCore(options =>
            {
                options.UseEntityFrameworkCore()
                    .UseDbContext<ApplicationDbContext>()
                    .ReplaceDefaultEntities<Guid>();
            })

            .AddServer(options =>
            {
                options.SetIssuer(issuerUri);

                options.SetAuthorizationEndpointUris(
                    "/connect/authorize");

                options.SetTokenEndpointUris(
                    "/connect/token");

                options.SetEndSessionEndpointUris(
                    "/connect/logout");

                options.AllowAuthorizationCodeFlow();
                options.AllowRefreshTokenFlow();

                options.RequireProofKeyForCodeExchange();

                options.Configure(options =>
                {
                    options.CodeChallengeMethods.Remove(
                        OpenIddictConstants.CodeChallengeMethods.Plain);
                });

                options.RegisterScopes(
                    OpenIddictConstants.Scopes.OpenId,
                    OpenIddictConstants.Scopes.Profile,
                    OpenIddictConstants.Scopes.Email,
                    OpenIddictConstants.Scopes.OfflineAccess,
                    "crm_api");

                options.SetAuthorizationCodeLifetime(
                    TimeSpan.FromMinutes(5));

                options.SetAccessTokenLifetime(
                    TimeSpan.FromMinutes(10));

                options.SetRefreshTokenLifetime(
                    TimeSpan.FromDays(14));

                options.SetRefreshTokenReuseLeeway(
                    TimeSpan.FromSeconds(30));

                if (environment.IsDevelopment())
                {
                    options.AddDevelopmentEncryptionCertificate();
                    options.AddDevelopmentSigningCertificate();
                }
                else
                {
                    throw new InvalidOperationException(
                        "Production signing and encryption certificates " +
                        "must be configured before running outside Development.");
                }

                options.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableEndSessionEndpointPassthrough();
            })

            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });

        return services;
    }
}
