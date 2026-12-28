using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication.External;
using Infrastructure.Identity.Services.Authentication.External.Exceptions;
using Infrastructure.Identity.Services.Authentication.External.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Infrastructure.Identity.Services.Authentication.External;

public sealed class ExternalUserProvisioningServiceTests
{
    [Fact]
    public async Task ProvisionAsync_CreatesConfirmedUserAndLinksProvider()
    {
        ApplicationUser? createdUser = null;
        UserLoginInfo? linkedLogin = null;
        var userManager = CreateUserManager();
        userManager.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>()))
            .Callback<ApplicationUser>(user =>
            {
                user.Id = Guid.NewGuid();
                createdUser = user;
            })
            .ReturnsAsync(IdentityResult.Success);
        userManager.Setup(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()))
            .Callback<ApplicationUser, UserLoginInfo>((_, login) => linkedLogin = login)
            .ReturnsAsync(IdentityResult.Success);
        var service = new ExternalUserProvisioningService(userManager.Object);

        var userId = await service.ProvisionAsync(
            new ExternalUserProvisioningRequest("Google", "provider-42", "person@example.test", "Person", "Test"),
            TestContext.Current.CancellationToken);

        Assert.NotEqual(Guid.Empty, userId);
        Assert.Equal("person@example.test", createdUser?.Email);
        Assert.True(createdUser?.EmailConfirmed);
        Assert.Equal("Person", createdUser?.FirstName);
        Assert.Equal("Test", createdUser?.LastName);
        Assert.StartsWith("google_", createdUser?.UserName);
        Assert.Equal("Google", linkedLogin?.LoginProvider);
        Assert.Equal("provider-42", linkedLogin?.ProviderKey);
    }

    [Fact]
    public async Task ProvisionAsync_ThrowsWhenIdentityCannotCreateUser()
    {
        var userManager = CreateUserManager();
        userManager.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Code = "create_failed" }));
        var service = new ExternalUserProvisioningService(userManager.Object);

        var exception = await Assert.ThrowsAsync<ExternalUserProvisioningException>(() =>
            service.ProvisionAsync(
                new ExternalUserProvisioningRequest("Google", "provider-42", "person@example.test", "Person", "Test"),
                TestContext.Current.CancellationToken));

        Assert.Equal("user_creation_failed", exception.ErrorCode);
        userManager.Verify(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()), Times.Never);
    }

    [Fact]
    public async Task ProvisionAsync_ThrowsWhenProviderLinkFails()
    {
        var userManager = CreateUserManager();
        userManager.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Success);
        userManager.Setup(x => x.AddLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<UserLoginInfo>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Code = "link_failed" }));
        var service = new ExternalUserProvisioningService(userManager.Object);

        var exception = await Assert.ThrowsAsync<ExternalUserProvisioningException>(() =>
            service.ProvisionAsync(
                new ExternalUserProvisioningRequest("GitHub", "provider-42", "person@example.test", "Person", "Test"),
                TestContext.Current.CancellationToken));

        Assert.Equal("external_account_link_failed", exception.ErrorCode);
    }

    [Fact]
    public async Task ProvisionAsync_ObservesCancellationBeforeCreatingUser()
    {
        var userManager = CreateUserManager();
        var service = new ExternalUserProvisioningService(userManager.Object);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ProvisionAsync(
            new ExternalUserProvisioningRequest("GitHub", "provider-42", "person@example.test", "Person", "Test"),
            cancellation.Token));

        userManager.Verify(x => x.CreateAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManager() => new(
        new Mock<IUserStore<ApplicationUser>>().Object,
        Options.Create(new IdentityOptions()),
        new PasswordHasher<ApplicationUser>(),
        Array.Empty<IUserValidator<ApplicationUser>>(),
        Array.Empty<IPasswordValidator<ApplicationUser>>(),
        new UpperInvariantLookupNormalizer(),
        new IdentityErrorDescriber(),
        null!,
        Mock.Of<Microsoft.Extensions.Logging.ILogger<UserManager<ApplicationUser>>>());
}
