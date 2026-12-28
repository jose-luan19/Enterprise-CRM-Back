using Application.Models.Authentication;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication.Registration;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Infrastructure.Identity.Services.Authentication.Registration;

public sealed class IdentityRegistrationServiceTests
{
    [Fact]
    public async Task CreateUserAsync_TrimsNamesAndReturnsCreatedUserId()
    {
        ApplicationUser? createdUser = null;
        var users = CreateUserManager();
        users.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), "password"))
            .Callback<ApplicationUser, string>((user, _) =>
            {
                user.Id = Guid.NewGuid();
                createdUser = user;
            })
            .ReturnsAsync(IdentityResult.Success);
        var service = new IdentityRegistrationService(users.Object);

        UserRegistrationResult result = await service.CreateUserAsync(
            "  Casey ", "  Jones  ", "casey@example.test", "password");

        Assert.True(result.Succeeded);
        Assert.Equal(createdUser?.Id, result.UserId);
        Assert.Equal("Casey", createdUser?.FirstName);
        Assert.Equal("Jones", createdUser?.LastName);
        Assert.Equal("casey@example.test", createdUser?.Email);
        Assert.False(createdUser?.EmailConfirmed);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task CreateUserAsync_ReturnsIdentityErrorsWhenCreationFails()
    {
        var users = CreateUserManager();
        users.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Password is not accepted." }));
        var service = new IdentityRegistrationService(users.Object);

        var result = await service.CreateUserAsync("Casey", "Jones", "casey@example.test", "weak");

        Assert.False(result.Succeeded);
        Assert.Null(result.UserId);
        Assert.Equal(new[] { "Password is not accepted." }, result.Errors);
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
