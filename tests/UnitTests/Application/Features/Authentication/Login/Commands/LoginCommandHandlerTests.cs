using Application.Features.Authentication.Login.Commands;
using Application.Interfaces.Authentication;
using Moq;

namespace UnitTests.Application.Features.Authentication.Login.Commands;

public sealed class LoginCommandHandlerTests
{
    private readonly Mock<IAuthenticationService> _authService = new();
    private readonly LoginCommandHandler _handler;

    public LoginCommandHandlerTests()
    {
        _handler = new LoginCommandHandler(_authService.Object);
    }

    [Fact]
    public async Task Handle_ReturnsTrue_WhenAuthenticationSucceeds()
    {
        _authService.Setup(s => s.SignInAsync("user@example.test", "Password123!"))
            .ReturnsAsync(true);

        var result = await _handler.Handle(new LoginCommand("user@example.test", "Password123!"), CancellationToken.None);

        Assert.True(result);
        _authService.Verify(s => s.SignInAsync("user@example.test", "Password123!"), Times.Once);
    }

    [Fact]
    public async Task Handle_ReturnsFalse_WhenAuthenticationFails()
    {
        _authService.Setup(s => s.SignInAsync("user@example.test", "WrongPassword123!"))
            .ReturnsAsync(false);

        var result = await _handler.Handle(new LoginCommand("user@example.test", "WrongPassword123!"), CancellationToken.None);

        Assert.False(result);
        _authService.Verify(s => s.SignInAsync("user@example.test", "WrongPassword123!"), Times.Once);
    }
}
