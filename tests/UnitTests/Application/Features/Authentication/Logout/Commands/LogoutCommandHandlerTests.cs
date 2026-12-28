using Application.Features.Authentication.Logout.Commands;
using Application.Interfaces.Authentication;
using Moq;

namespace UnitTests.Application.Features.Authentication.Logout.Commands;

public sealed class LogoutCommandHandlerTests
{
    private readonly Mock<IAuthenticationService> _authService = new();
    private readonly LogoutCommandHandler _handler;

    public LogoutCommandHandlerTests()
    {
        _handler = new LogoutCommandHandler(_authService.Object);
    }

    [Fact]
    public async Task Handle_CallsSignOutAsyncOnce()
    {
        await _handler.Handle(new LogoutCommand(), CancellationToken.None);

        _authService.Verify(s => s.SignOutAsync(), Times.Once);
    }
}
