using Application.Features.Authentication.ConfirmEmail.Commands;
using Application.Interfaces.Authentication;
using Moq;

namespace UnitTests.Application.Features.Authentication.ConfirmEmail.Commands;

public sealed class ConfirmEmailCommandHandlerTests
{
    [Fact]
    public async Task Handle_ForwardsAllConfirmationData()
    {
        var service = new Mock<IEmailConfirmationService>();
        var userId = Guid.NewGuid();
        using var source = new CancellationTokenSource();
        var handler = new ConfirmEmailCommandHandler(service.Object);

        await handler.Handle(new ConfirmEmailCommand(userId, "token", "external-link"), source.Token);

        service.Verify(item => item.ConfirmAsync(userId, "token", "external-link", source.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_WithoutExternalLink_ForwardsNullExternalLink()
    {
        var service = new Mock<IEmailConfirmationService>();
        var userId = Guid.NewGuid();
        var handler = new ConfirmEmailCommandHandler(service.Object);

        await handler.Handle(new ConfirmEmailCommand(userId, "token"), CancellationToken.None);

        service.Verify(item => item.ConfirmAsync(userId, "token", null, CancellationToken.None), Times.Once);
    }
}
