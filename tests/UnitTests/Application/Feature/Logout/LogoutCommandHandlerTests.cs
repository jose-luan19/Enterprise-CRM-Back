using Application.Features.Login.Commands;
using Application.Features.Logout.Commands;
using Application.Interfaces.Services;
using Moq;

namespace UnitTests.Application.Feature.Logout;

public class LogoutCommandHandlerTests
{
    private readonly Mock<IAuthenticationService> _mockAuthService;
    private readonly LogoutCommandHandler _handler;
    public LogoutCommandHandlerTests()
    {
        _mockAuthService = new Mock<IAuthenticationService>();
        _handler = new(_mockAuthService.Object);
    }
    [Fact]
    public async Task LoginCommandHandler_ReturnsTrue_WhenAuthenticationSucceeds()
    {
        // Arrange
        _mockAuthService.Setup(s => s.SignOutAsync());
        var command = new LogoutCommand();

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        _mockAuthService.Verify(s => s.SignOutAsync(), Times.Once);
    }

}
