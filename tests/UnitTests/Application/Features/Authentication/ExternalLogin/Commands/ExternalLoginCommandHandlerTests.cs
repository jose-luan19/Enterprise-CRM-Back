using Application.Features.Authentication.ExternalLogin.Commands;
using Application.Interfaces.Authentication;
using Application.Models.Authentication.External;
using Moq;

namespace UnitTests.Application.Features.Authentication.ExternalLogin.Commands;

public sealed class ExternalLoginCommandHandlerTests
{
    [Fact]
    public async Task Handle_ReturnsAuthenticationServiceResult()
    {
        var expected = new ExternalLoginResult(true, false, "/customers", null);
        var service = new Mock<IExternalAuthenticationService>();
        service.Setup(item => item.CompleteLoginAsync("provider-error", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);
        var handler = new ExternalLoginCommandHandler(service.Object);

        var result = await handler.Handle(new ExternalLoginCommand("provider-error"), TestContext.Current.CancellationToken);

        Assert.Same(expected, result);
        service.Verify(item => item.CompleteLoginAsync("provider-error", TestContext.Current.CancellationToken), Times.Once);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("access_denied")]
    public async Task Handle_ForwardsRemoteErrorAndCancellationToken(string? remoteError)
    {
        var expected = new ExternalLoginResult(false, false, null, "external_provider_error");
        var service = new Mock<IExternalAuthenticationService>();
        using var source = new CancellationTokenSource();
        service.Setup(item => item.CompleteLoginAsync(remoteError, source.Token)).ReturnsAsync(expected);
        var handler = new ExternalLoginCommandHandler(service.Object);

        var result = await handler.Handle(new ExternalLoginCommand(remoteError), source.Token);

        Assert.Same(expected, result);
        service.Verify(item => item.CompleteLoginAsync(remoteError, source.Token), Times.Once);
    }
}
