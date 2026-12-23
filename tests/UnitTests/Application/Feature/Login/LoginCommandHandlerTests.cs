using Application.Features.Authentication.Login.Commands;
using Application.Interfaces.Authentication;
using Moq;

namespace UnitTests.Application.Feature.Login;

public class LoginCommandHandlerTests
{

    private readonly Mock<IAuthenticationService> _mockAuthService;
    private readonly LoginCommandHandler _handler;

    public LoginCommandHandlerTests()
    {
        _mockAuthService = new Mock<IAuthenticationService>();
        _handler = new(_mockAuthService.Object);
    }


    [Fact]
    public async Task LoginCommandHandler_ReturnsTrue_WhenAuthenticationSucceeds()
    {
        // Arrange
        _mockAuthService.Setup(s => s.SignInAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(true);
        var command = new LoginCommand("", "");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task LoginCommandHandler_ReturnsFalse_WhenAuthenticationFails()
    {
        // Arrange
        _mockAuthService.Setup(s => s.SignInAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(false);
        var command = new LoginCommand("", "");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.False(result);
    }
}
