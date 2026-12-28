using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Infrastructure.Identity.Services.Authentication;

public sealed class IdentityAuthenticationServiceTests
{
    [Fact]
    public async Task SignInAsync_ReturnsFalseWhenEmailDoesNotMatchAnAccount()
    {
        var users = CreateUserManager();
        users.Setup(x => x.FindByEmailAsync("missing@example.test")).ReturnsAsync((ApplicationUser?)null);
        var signIn = CreateSignInManager(users.Object);
        var service = new IdentityAuthenticationService(signIn.Object, users.Object);

        var result = await service.SignInAsync("missing@example.test", "password");

        Assert.False(result);
        signIn.Verify(x => x.PasswordSignInAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SignInAsync_ReturnsPasswordSignInResult(bool succeeded)
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Casey", LastName = "Jones" };
        var users = CreateUserManager();
        users.Setup(x => x.FindByEmailAsync("casey@example.test")).ReturnsAsync(user);
        var signIn = CreateSignInManager(users.Object);
        signIn.Setup(x => x.PasswordSignInAsync(user, "password", false, true))
            .ReturnsAsync(succeeded ? SignInResult.Success : SignInResult.Failed);
        var service = new IdentityAuthenticationService(signIn.Object, users.Object);

        var result = await service.SignInAsync("casey@example.test", "password");

        Assert.Equal(succeeded, result);
        signIn.Verify(x => x.PasswordSignInAsync(user, "password", false, true), Times.Once);
    }

    [Fact]
    public async Task SignOutAsync_DelegatesToSignInManager()
    {
        var users = CreateUserManager();
        var signIn = CreateSignInManager(users.Object);
        signIn.Setup(x => x.SignOutAsync()).Returns(Task.CompletedTask);
        var service = new IdentityAuthenticationService(signIn.Object, users.Object);

        await service.SignOutAsync();

        signIn.Verify(x => x.SignOutAsync(), Times.Once);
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

    private static Mock<SignInManager<ApplicationUser>> CreateSignInManager(UserManager<ApplicationUser> userManager) => new(
        userManager,
        Mock.Of<IHttpContextAccessor>(),
        Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(),
        Options.Create(new IdentityOptions()),
        Mock.Of<Microsoft.Extensions.Logging.ILogger<SignInManager<ApplicationUser>>>(),
        Mock.Of<IAuthenticationSchemeProvider>(),
        Mock.Of<IUserConfirmation<ApplicationUser>>());
}
