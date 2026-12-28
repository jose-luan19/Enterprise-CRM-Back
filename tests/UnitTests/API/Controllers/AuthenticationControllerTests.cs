using System.Security.Claims;
using Application.Features.Authentication.ConfirmEmail.Commands;
using Application.Features.Authentication.Login.Commands;
using Application.Features.Authentication.Logout.Commands;
using Application.Features.Authentication.Register.Commands;
using Application.Features.Authentication.ResendEmail.Commands;
using Enterprise_CRM_Back.Controllers;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace UnitTests.API.Controllers;

public sealed class AuthenticationControllerTests
{
    private readonly Mock<ISender> _senderMock = new();
    private readonly Mock<IAntiforgery> _antiforgeryMock = new();
    private readonly AuthenticationController _controller;

    public AuthenticationControllerTests()
    {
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
        const string expectedToken = "test-antiforgery-token";

        _antiforgeryMock
            .Setup(x => x.GetAndStoreTokens(
                It.IsAny<HttpContext>()))
            .Returns(new AntiforgeryTokenSet(
                expectedToken,
                "cookie-token",
                "form-field",
                "header-name"));

        var result = _controller.GetAntiforgeryToken();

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
        var command = new LoginCommand(
            "user@example.com",
            "Password123!");

        _senderMock
            .Setup(x => x.Send(
                It.IsAny<LoginCommand>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _controller.Login(command);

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
        var command = new LoginCommand(
            "user@example.com",
            "WrongPassword123!");

        _senderMock
            .Setup(x => x.Send(
                It.IsAny<LoginCommand>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _controller.Login(command);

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
        _senderMock
            .Setup(x => x.Send(
                It.IsAny<LogoutCommand>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _controller.Logout();

        Assert.IsType<NoContentResult>(result);

        _senderMock.Verify(
            x => x.Send(
                It.IsAny<IRequest>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public void GetCurrentUser_WithoutIdentifier_ReturnsUnauthorized()
    {
        var result = _controller.GetCurrentUser();
        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public void GetCurrentUser_WithSubjectAndAdminRole_ReturnsDistinctClaimsAndAdminType()
    {
        _controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", "user-1"),
            new Claim(ClaimTypes.Email, "person@example.test"),
            new Claim(ClaimTypes.Name, "Person"),
            new Claim(ClaimTypes.Role, "Member"),
            new Claim(ClaimTypes.Role, "Member"),
            new Claim(ClaimTypes.Role, "PlatformAdmin"),
        ], "test"));

        var result = Assert.IsType<OkObjectResult>(_controller.GetCurrentUser());

        Assert.NotNull(result.Value);
        Assert.Equal("user-1", result.Value.GetType().GetProperty("id")?.GetValue(result.Value));
        Assert.Equal("PlatformAdmin", result.Value.GetType().GetProperty("userType")?.GetValue(result.Value));
        Assert.Equal(2, ((string[])result.Value.GetType().GetProperty("roles")!.GetValue(result.Value)!).Length);
    }

    [Fact]
    public void GetCurrentUser_WithNameIdentifierAndMemberRole_ReturnsMemberType()
    {
        _controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "user-2"),
            new Claim(ClaimTypes.Role, "Member"),
        ], "test"));

        var result = Assert.IsType<OkObjectResult>(_controller.GetCurrentUser());

        Assert.NotNull(result.Value);
        Assert.Equal("user-2", result.Value.GetType().GetProperty("id")?.GetValue(result.Value));
        Assert.Equal("Member", result.Value.GetType().GetProperty("userType")?.GetValue(result.Value));
    }

    [Fact]
    public async Task Register_SendsCommandAndReturnsNoContent()
    {
        _senderMock.Setup(item => item.Send(It.IsAny<IRequest>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var request = new RegisterCommand("First", "Last", "person@example.test", "Strong1!", "Org", "DOC");

        var result = await _controller.Register(request);

        Assert.IsType<NoContentResult>(result);
        _senderMock.Verify(item => item.Send(It.Is<IRequest>(command => command.Equals(request)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmEmail_ForwardsRequestAndCancellationToken()
    {
        using var source = new CancellationTokenSource();
        var request = new ConfirmEmailCommand(Guid.NewGuid(), "token", "external-link");
        _senderMock.Setup(item => item.Send(It.IsAny<IRequest>(), source.Token)).Returns(Task.CompletedTask);

        var result = await _controller.ConfirmEmail(request, source.Token);

        Assert.IsType<NoContentResult>(result);
        _senderMock.Verify(item => item.Send(It.Is<IRequest>(command => command.Equals(request)), source.Token), Times.Once);
    }

    [Fact]
    public async Task ResendEmailConfirmation_ForwardsRequestAndReturnsNoContent()
    {
        var request = new ResendEmailConfirmationCommand("person@example.test");
        _senderMock.Setup(item => item.Send(It.IsAny<IRequest>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var result = await _controller.ResendEmailConfirmation(request, TestContext.Current.CancellationToken);

        Assert.IsType<NoContentResult>(result);
        _senderMock.Verify(item => item.Send(It.Is<IRequest>(command => command.Equals(request)), TestContext.Current.CancellationToken), Times.Once);
    }
}
