using Application.Interfaces.Context;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Infrastructure.Identity.Models;
using Infrastructure.Identity.Services.Authentication.External;
using Infrastructure.Identity.Services.Authentication.External.Interfaces;
using Infrastructure.Identity.Services.Authentication.External.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;

namespace UnitTests.Infrastructure.Identity.Services.Authentication.External;

public sealed class ExternalRegistrationServiceTests
{
    [Fact]
    public async Task RegisterAsync_ProvisionsNewUserAndCommitsOrganization()
    {
        var userId = Guid.NewGuid();
        var users = CreateUserManager();
        var provisioning = new Mock<IExternalUserProvisioningService>();
        provisioning.Setup(x => x.ProvisionAsync(It.IsAny<ExternalUserProvisioningRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(userId);
        var completion = new Mock<IRegistrationCompletionService>();
        var unitOfWork = CreateUnitOfWork();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.UseUserActor(userId)).Returns(Mock.Of<IDisposable>());
        var service = new ExternalRegistrationService(users.Object, provisioning.Object, completion.Object, unitOfWork.Object, actor.Object);
        var request = CreateRequest();

        var result = await service.RegisterAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(userId, result.UserId);
        Assert.True(result.UserCreated);
        provisioning.Verify(x => x.ProvisionAsync(It.Is<ExternalUserProvisioningRequest>(data =>
            data.Provider == request.Provider && data.ProviderKey == request.ProviderKey && data.Email == request.Email),
            TestContext.Current.CancellationToken), Times.Once);
        completion.Verify(x => x.CompleteAsync(userId, request.OrganizationName, request.Document, TestContext.Current.CancellationToken), Times.Once);
        unitOfWork.Verify(x => x.CommitTransactionAsync(TestContext.Current.CancellationToken), Times.Once);
        unitOfWork.Verify(x => x.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_UsesExistingLinkedUserWithoutProvisioning()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), FirstName = "Person", LastName = "Test" };
        var users = CreateUserManager();
        users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync(user);
        var provisioning = new Mock<IExternalUserProvisioningService>();
        var completion = new Mock<IRegistrationCompletionService>();
        var unitOfWork = CreateUnitOfWork();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.UseUserActor(user.Id)).Returns(Mock.Of<IDisposable>());
        var service = new ExternalRegistrationService(users.Object, provisioning.Object, completion.Object, unitOfWork.Object, actor.Object);

        var result = await service.RegisterAsync(CreateRequest(user.Id), TestContext.Current.CancellationToken);

        Assert.Equal(user.Id, result.UserId);
        Assert.False(result.UserCreated);
        provisioning.VerifyNoOtherCalls();
        unitOfWork.Verify(x => x.CommitTransactionAsync(TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_RollsBackWhenExternalLoginDoesNotBelongToRequestedUser()
    {
        var users = CreateUserManager();
        users.Setup(x => x.FindByLoginAsync("Google", "provider-key")).ReturnsAsync((ApplicationUser?)null);
        var unitOfWork = CreateUnitOfWork();
        var service = new ExternalRegistrationService(
            users.Object,
            Mock.Of<IExternalUserProvisioningService>(),
            Mock.Of<IRegistrationCompletionService>(),
            unitOfWork.Object,
            Mock.Of<ICurrentActorService>());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterAsync(CreateRequest(Guid.NewGuid()), TestContext.Current.CancellationToken));

        unitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
        unitOfWork.Verify(x => x.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_RollsBackWhenOrganizationCompletionFails()
    {
        var userId = Guid.NewGuid();
        var provisioning = new Mock<IExternalUserProvisioningService>();
        provisioning.Setup(x => x.ProvisionAsync(It.IsAny<ExternalUserProvisioningRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(userId);
        var completion = new Mock<IRegistrationCompletionService>();
        completion.Setup(x => x.CompleteAsync(userId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("organization failed"));
        var unitOfWork = CreateUnitOfWork();
        var actor = new Mock<ICurrentActorService>();
        actor.Setup(x => x.UseUserActor(userId)).Returns(Mock.Of<IDisposable>());
        var service = new ExternalRegistrationService(
            CreateUserManager().Object,
            provisioning.Object,
            completion.Object,
            unitOfWork.Object,
            actor.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterAsync(CreateRequest(), TestContext.Current.CancellationToken));

        unitOfWork.Verify(x => x.RollbackTransactionAsync(CancellationToken.None), Times.Once);
        unitOfWork.Verify(x => x.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ExternalRegistrationRequest CreateRequest(Guid? existingUserId = null) =>
        new(existingUserId, "Google", "provider-key", "person@example.test", "Person", "Test", "Northwind", "DOC-1");

    private static Mock<IUnitOfWork> CreateUnitOfWork()
    {
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(x => x.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .Returns(System.Threading.Tasks.Task.CompletedTask);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        unitOfWork.Setup(x => x.CommitTransactionAsync(It.IsAny<CancellationToken>())).Returns(System.Threading.Tasks.Task.CompletedTask);
        unitOfWork.Setup(x => x.RollbackTransactionAsync(It.IsAny<CancellationToken>())).Returns(System.Threading.Tasks.Task.CompletedTask);
        return unitOfWork;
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
