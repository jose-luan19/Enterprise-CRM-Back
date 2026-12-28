using Application.Features.Authentication.Register.Commands;
using Application.Interfaces.Authentication;
using Application.Interfaces.Context;
using Application.Interfaces.Organizations;
using Application.Interfaces.Repositories;
using Application.Models.Authentication;
using Moq;
using System.Data;

namespace UnitTests.Application.Features.Authentication.Register.Commands;

public sealed class RegisterCommandHandlerTests
{
    private readonly Mock<IUserRegistrationService> _users = new();
    private readonly Mock<IRegistrationCompletionService> _registration = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IEmailConfirmationService> _emails = new();
    private readonly Mock<ICurrentActorService> _actor = new();
    private readonly RegisterCommandHandler _handler;

    public RegisterCommandHandlerTests()
    {
        _actor.Setup(service => service.UseUserActor(It.IsAny<Guid>())).Returns(Mock.Of<IDisposable>());
        _handler = new RegisterCommandHandler(
            _users.Object, _registration.Object, _unitOfWork.Object, _emails.Object, _actor.Object);
    }

    [Fact]
    public async Task Handle_WhenRegistrationSucceeds_CommitsAndSendsConfirmation()
    {
        var userId = Guid.NewGuid();
        var command = new RegisterCommand("First", "Last", "person@example.test", "Strong1!", "Org", "DOC");
        _users.Setup(service => service.CreateUserAsync(command.FirstName, command.LastName, command.Email, command.Password))
            .ReturnsAsync(new UserRegistrationResult(true, userId, []));

        await _handler.Handle(command, CancellationToken.None);

        _registration.Verify(service => service.CompleteAsync(userId, "Org", "DOC", It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(service => service.BeginTransactionAsync(IsolationLevel.ReadCommitted, It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(service => service.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(service => service.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(service => service.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _emails.Verify(service => service.SendConfirmationAsync(userId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenUserCreationFails_RollsBackAndDoesNotSendEmail()
    {
        _users.Setup(service => service.CreateUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new UserRegistrationResult(false, null, ["Email is already used."]));

        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() =>
            _handler.Handle(new RegisterCommand("First", "Last", "person@example.test", "Strong1!", "Org", "DOC"), CancellationToken.None));

        _unitOfWork.Verify(service => service.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(service => service.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _emails.Verify(service => service.SendConfirmationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenRegistrationCompletionFails_RollsBack()
    {
        var userId = Guid.NewGuid();
        _users.Setup(service => service.CreateUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new UserRegistrationResult(true, userId, []));
        _registration.Setup(service => service.CompleteAsync(userId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("organization failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(new RegisterCommand("First", "Last", "person@example.test", "Strong1!", "Org", "DOC"), CancellationToken.None));

        _unitOfWork.Verify(service => service.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(service => service.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _emails.Verify(service => service.SendConfirmationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenRegistrationSucceedsWithoutUserId_RollsBack()
    {
        _users.Setup(service => service.CreateUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new UserRegistrationResult(true, null, []));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(new RegisterCommand("First", "Last", "person@example.test", "Strong1!", "Org", "DOC"), CancellationToken.None));

        _unitOfWork.Verify(service => service.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenEmailSendFailsAfterCommit_DoesNotRollbackCommittedRegistration()
    {
        var userId = Guid.NewGuid();
        _users.Setup(service => service.CreateUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new UserRegistrationResult(true, userId, []));
        _emails.Setup(service => service.SendConfirmationAsync(userId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("mail failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _handler.Handle(new RegisterCommand("First", "Last", "person@example.test", "Strong1!", "Org", "DOC"), CancellationToken.None));

        _unitOfWork.Verify(service => service.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(service => service.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
