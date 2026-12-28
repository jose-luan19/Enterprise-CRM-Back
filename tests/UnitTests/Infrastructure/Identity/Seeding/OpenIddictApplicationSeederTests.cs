using Infrastructure.Identity.Seeding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Moq;
using OpenIddict.Abstractions;
using Task = System.Threading.Tasks.Task;

namespace UnitTests.Infrastructure.Identity.Seeding;

public sealed class OpenIddictApplicationSeederTests
{
    [Fact]
    public async Task SeedAsync_CreatesPublicClientWithUrisAndRequiredPermissions()
    {
        var manager = new Mock<IOpenIddictApplicationManager>();
        manager.Setup(x => x.FindByClientIdAsync("crm-angular", It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<object?>((object?)null));
        var serviceProvider = new ServiceCollection().AddSingleton(manager.Object).BuildServiceProvider();
        var configuration = CreateConfiguration("crm-angular", ["http://localhost:4200/auth/callback"], ["http://localhost:4200/logout/callback"]);

        await OpenIddictApplicationSeeder.SeedAsync(serviceProvider, configuration, CreateEnvironment("Development"));

        manager.Verify(x => x.CreateAsync(It.Is<OpenIddictApplicationDescriptor>(descriptor =>
            descriptor.ClientId == "crm-angular" &&
            descriptor.RedirectUris.Contains(new Uri("http://localhost:4200/auth/callback")) &&
            descriptor.PostLogoutRedirectUris.Contains(new Uri("http://localhost:4200/logout/callback")) &&
            descriptor.Permissions.Contains(OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode) &&
            descriptor.Requirements.Contains(OpenIddictConstants.Requirements.Features.ProofKeyForCodeExchange)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SeedAsync_UpdatesExistingClient()
    {
        var manager = new Mock<IOpenIddictApplicationManager>();
        var existing = new object();
        manager.Setup(x => x.FindByClientIdAsync("crm-angular", It.IsAny<CancellationToken>()))
            .Returns(new ValueTask<object?>(existing));
        var serviceProvider = new ServiceCollection().AddSingleton(manager.Object).BuildServiceProvider();
        var configuration = CreateConfiguration("crm-angular", ["https://crm.example.test/callback"], ["https://crm.example.test/logout"]);

        await OpenIddictApplicationSeeder.SeedAsync(serviceProvider, configuration, CreateEnvironment("Production"));

        manager.Verify(x => x.UpdateAsync(existing, It.Is<OpenIddictApplicationDescriptor>(descriptor =>
            descriptor.ClientId == "crm-angular"), It.IsAny<CancellationToken>()), Times.Once);
        manager.Verify(x => x.CreateAsync(It.IsAny<OpenIddictApplicationDescriptor>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SeedAsync_RequiresClientId()
    {
        var manager = new Mock<IOpenIddictApplicationManager>();
        var serviceProvider = new ServiceCollection().AddSingleton(manager.Object).BuildServiceProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(() => OpenIddictApplicationSeeder.SeedAsync(
            serviceProvider,
            CreateConfiguration(null, ["http://localhost:4200/callback"], ["http://localhost:4200/logout"]),
            CreateEnvironment("Development")));

        manager.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SeedAsync_RequiresAtLeastOneRedirectUri()
    {
        var manager = new Mock<IOpenIddictApplicationManager>();
        var serviceProvider = new ServiceCollection().AddSingleton(manager.Object).BuildServiceProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(() => OpenIddictApplicationSeeder.SeedAsync(
            serviceProvider,
            CreateConfiguration("crm-angular", [], ["http://localhost:4200/logout"]),
            CreateEnvironment("Development")));

        manager.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("http://crm.example.test/callback", "Development")]
    [InlineData("http://localhost:4200/callback#fragment", "Development")]
    [InlineData("https://user:password@crm.example.test/callback", "Production")]
    [InlineData("http://localhost:4200/callback", "Production")]
    public async Task SeedAsync_RejectsUnsafeRedirectUri(string redirectUri, string environmentName)
    {
        var manager = new Mock<IOpenIddictApplicationManager>();
        var serviceProvider = new ServiceCollection().AddSingleton(manager.Object).BuildServiceProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(() => OpenIddictApplicationSeeder.SeedAsync(
            serviceProvider,
            CreateConfiguration("crm-angular", [redirectUri], ["https://crm.example.test/logout"]),
            CreateEnvironment(environmentName)));

        manager.VerifyNoOtherCalls();
    }

    private static IConfiguration CreateConfiguration(
        string? clientId,
        string[] redirectUris,
        string[] postLogoutRedirectUris)
    {
        var values = new Dictionary<string, string?>
        {
            ["OpenIddict:Clients:Angular:ClientId"] = clientId
        };
        for (var index = 0; index < redirectUris.Length; index++)
            values[$"OpenIddict:Clients:Angular:RedirectUris:{index}"] = redirectUris[index];
        for (var index = 0; index < postLogoutRedirectUris.Length; index++)
            values[$"OpenIddict:Clients:Angular:PostLogoutRedirectUris:{index}"] = postLogoutRedirectUris[index];
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static IHostEnvironment CreateEnvironment(string name) => new TestHostEnvironment(name);

    private sealed class TestHostEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "UnitTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
