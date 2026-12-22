using Application.Features.Authentication.Login.Commands;
using Application.Features.Authentication.Logout.Commands;
using Enterprise_CRM_Back.Controllers;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace UnitTests.API.Controllers;

public class AuthenticationControllerTests
{
    private readonly Mock<ISender> _senderMock;
    private readonly Mock<IAntiforgery> _antiforgeryMock;
    private readonly AuthenticationController _controller;

    public AuthenticationControllerTests()
    {
        _senderMock = new Mock<ISender>();
        _antiforgeryMock = new Mock<IAntiforgery>();

        _controller = new AuthenticationController(
            _senderMock.Object,
            _antiforgeryMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }

    [Fact]
    public void GetAntiforgeryToken_ShouldReturnOkWithRequestToken()
    {
        // Arrange
        const string expectedToken = "test-antiforgery-token";

        _antiforgeryMock
            .Setup(x => x.GetAndStoreTokens(
                It.IsAny<HttpContext>()))
            .Returns(new AntiforgeryTokenSet(
                expectedToken,
                "cookie-token",
                "form-field",
                "header-name"));

        // Act
        var result = _controller.GetAntiforgeryToken();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);

        Assert.NotNull(okResult.Value);

        var tokenProperty = okResult.Value.GetType()
            .GetProperty("RequestToken");

        Assert.NotNull(tokenProperty);

        Assert.Equal(
            expectedToken,
            tokenProperty.GetValue(okResult.Value));

        _antiforgeryMock.Verify(
            x => x.GetAndStoreTokens(
                It.IsAny<HttpContext>()),
            Times.Once);
    }

    [Fact]
    public async Task Login_WhenCredentialsAreValid_ShouldReturnNoContent()
    {
        // Arrange
        var command = new LoginCommand(
            "user@example.com",
            "Password123!");

        _senderMock
            .Setup(x => x.Send(
                It.IsAny<LoginCommand>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.Login(command);

        // Assert
        Assert.IsType<NoContentResult>(result);

        _senderMock.Verify(
            x => x.Send(
                It.Is<LoginCommand>(request =>
                    request.Email == command.Email &&
                    request.Password == command.Password),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Login_WhenCredentialsAreInvalid_ShouldReturnUnauthorized()
    {
        // Arrange
        var command = new LoginCommand(
            "user@example.com",
            "WrongPassword123!");

        _senderMock
            .Setup(x => x.Send(
                It.IsAny<LoginCommand>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.Login(command);

        // Assert
        var unauthorizedResult =
            Assert.IsType<UnauthorizedObjectResult>(result);

        Assert.Equal(401, unauthorizedResult.StatusCode);

        _senderMock.Verify(
            x => x.Send(
                It.IsAny<LoginCommand>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Logout_ShouldReturnNoContent()
    {
        // Arrange
        _senderMock
            .Setup(x => x.Send(
                It.IsAny<LogoutCommand>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _controller.Logout();

        // Assert
        Assert.IsType<NoContentResult>(result);

        _senderMock.Verify(
            x => x.Send(
                It.IsAny<IRequest>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
