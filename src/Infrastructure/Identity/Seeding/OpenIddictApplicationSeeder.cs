using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Abstractions;

namespace Infrastructure.Identity.Seeding;

public static class OpenIddictApplicationSeeder
{
    private const string AngularClientSection =
        "OpenIddict:Clients:Angular";

    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var section = configuration.GetSection(AngularClientSection);

        var clientId = section["ClientId"];

        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new InvalidOperationException(
                $"{AngularClientSection}:ClientId is required.");
        }

        var redirectUris = GetValidatedUris(
            section.GetSection("RedirectUris"),
            environment,
            "RedirectUris");

        var postLogoutRedirectUris = GetValidatedUris(
            section.GetSection("PostLogoutRedirectUris"),
            environment,
            "PostLogoutRedirectUris");

        var manager = serviceProvider
            .GetRequiredService<IOpenIddictApplicationManager>();

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            DisplayName = "Enterprise CRM Angular",
            ClientType = OpenIddictConstants.ClientTypes.Public,
            ConsentType = OpenIddictConstants.ConsentTypes.Implicit
        };

        foreach (var uri in redirectUris)
        {
            descriptor.RedirectUris.Add(uri);
        }

        foreach (var uri in postLogoutRedirectUris)
        {
            descriptor.PostLogoutRedirectUris.Add(uri);
        }

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.Endpoints.Authorization);

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.Endpoints.Token);

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.Endpoints.EndSession);

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode);

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.GrantTypes.RefreshToken);

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.ResponseTypes.Code);

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.Scopes.Email);

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.Scopes.Profile);

        descriptor.Permissions.Add(
            OpenIddictConstants.Permissions.Prefixes.Scope + "crm_api");

        descriptor.Requirements.Add(
            OpenIddictConstants.Requirements.Features.ProofKeyForCodeExchange);

        var application = await manager.FindByClientIdAsync(clientId);

        if (application is null)
        {
            await manager.CreateAsync(descriptor);
            return;
        }

        await manager.UpdateAsync(application, descriptor);
    }

    private static Uri[] GetValidatedUris(
        IConfigurationSection section,
        IHostEnvironment environment,
        string settingName)
    {
        var values = section.Get<string[]>() ?? [];

        if (values.Length == 0)
        {
            throw new InvalidOperationException(
                $"{AngularClientSection}:{settingName} must contain at least one URI.");
        }

        return values.Select(value =>
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                throw new InvalidOperationException(
                    $"Invalid URI configured in {AngularClientSection}:{settingName}.");
            }

            if (environment.IsDevelopment())
            {
                var isValidDevelopmentUri =
                    uri.Scheme == Uri.UriSchemeHttps ||
                    (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);

                if (!isValidDevelopmentUri)
                {
                    throw new InvalidOperationException(
                        $"Development URI must use HTTPS or HTTP on localhost: {value}");
                }
            }
            else if (uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback)
            {
                throw new InvalidOperationException(
                    $"Production URI must use HTTPS and cannot point to localhost: {value}");
            }

            return uri;
        }).ToArray();
    }
}
