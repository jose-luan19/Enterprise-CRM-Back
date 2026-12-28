using Application.Features.Authentication.ResendEmail.Commands;
using Application.Interfaces.Authentication;
using Moq;

namespace UnitTests.Application.Features.Authentication.ResendEmail.Commands;

public sealed class ResendEmailConfirmationCommandHandlerTests
{
    [Fact]
    public async Task Handle_ForwardsEmailAndCancellationToken()
    {
        var service = new Mock<IEmailConfirmationService>();
        using var source = new CancellationTokenSource();
        var handler = new ResendEmailConfirmationCommandHandler(service.Object);

        await handler.Handle(new ResendEmailConfirmationCommand("person@example.test"), source.Token);

        service.Verify(item => item.ResendConfirmationAsync("person@example.test", source.Token), Times.Once);
    }
}
