using Application.Exceptions;
using Application.Features.Organizations.AcceptInvitation.Commands;
using Application.Interfaces.Organizations;
using Application.Models.Organizations;
using Moq;

namespace UnitTests.Application.Features.Organizations.AcceptInvitation.Commands;

public sealed class AcceptInvitationCommandHandlerTests
{
    [Fact]
    public async Task Handle_MapsCommandToAcceptanceRequestAndReturnsServiceResult()
    {
        var expected = new InvitationAcceptanceResult(Guid.NewGuid(), Guid.NewGuid(), true);
        InvitationAcceptanceRequest? captured = null;
        var service = new Mock<IOrganizationInvitationAcceptanceService>();
        service.Setup(item => item.AcceptAsync(It.IsAny<InvitationAcceptanceRequest>(), It.IsAny<CancellationToken>()))
            .Callback<InvitationAcceptanceRequest, CancellationToken>((request, _) => captured = request)
            .ReturnsAsync(expected);
        var handler = new AcceptInvitationCommandHandler(service.Object);
        var command = new AcceptInvitationCommand("invite-token", "Casey", "Jones", "Strong1!");

        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        Assert.Same(expected, result);
        Assert.NotNull(captured);
        Assert.Equal(command.Token, captured.Token);
        Assert.Equal(command.FirstName, captured.FirstName);
        Assert.Equal(command.LastName, captured.LastName);
        Assert.Equal(command.Password, captured.Password);
        service.Verify(item => item.AcceptAsync(It.IsAny<InvitationAcceptanceRequest>(), TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task Handle_PreservesNullOptionalFieldsAndCancellationToken()
    {
        var expected = new InvitationAcceptanceResult(Guid.NewGuid(), Guid.NewGuid(), false);
        InvitationAcceptanceRequest? captured = null;
        var service = new Mock<IOrganizationInvitationAcceptanceService>();
        service.Setup(item => item.AcceptAsync(It.IsAny<InvitationAcceptanceRequest>(), It.IsAny<CancellationToken>()))
            .Callback<InvitationAcceptanceRequest, CancellationToken>((request, _) => captured = request)
            .ReturnsAsync(expected);
        var handler = new AcceptInvitationCommandHandler(service.Object);
        using var source = new CancellationTokenSource();

        var result = await handler.Handle(new AcceptInvitationCommand("token-only", null, null, null), source.Token);

        Assert.Equal(expected, result);
        Assert.NotNull(captured);
        Assert.Equal("token-only", captured.Token);
        Assert.Null(captured.FirstName);
        Assert.Null(captured.LastName);
        Assert.Null(captured.Password);
        service.Verify(item => item.AcceptAsync(It.IsAny<InvitationAcceptanceRequest>(), source.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenServiceThrows_PropagatesException()
    {
        var service = new Mock<IOrganizationInvitationAcceptanceService>();
        service.Setup(item => item.AcceptAsync(It.IsAny<InvitationAcceptanceRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BusinessConflictException("invitation_unavailable", "Invalid invitation."));
        var handler = new AcceptInvitationCommandHandler(service.Object);

        var exception = await Assert.ThrowsAsync<BusinessConflictException>(() =>
            handler.Handle(new AcceptInvitationCommand("bad-token", null, null, null), TestContext.Current.CancellationToken));

        Assert.Equal("invitation_unavailable", exception.Code);
    }
}
