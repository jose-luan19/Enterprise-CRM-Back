using Application.Exceptions;
using Enterprise_CRM_Back.ExceptionHandling;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace UnitTests.API.ExceptionHandling;

public sealed class IdentityOperationExceptionHandlerTests
{
    private static DefaultHttpContext CreateContext() => new()
    {
        Request = { Method = "POST", Path = "/Authentication/register" }
    };

    [Fact]
    public async Task TryHandleAsync_ReturnsValidationErrorsAsBadRequest()
    {
        var service = new Mock<IProblemDetailsService>();
        ProblemDetails? captured = null;
        service.Setup(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(context => captured = context.ProblemDetails)
            .Returns(new ValueTask<bool>(true));
        var handler = new IdentityOperationExceptionHandler(service.Object);
        var httpContext = CreateContext();

        var handled = await handler.TryHandleAsync(httpContext, new IdentityOperationException(["Password is weak."]), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, httpContext.Response.StatusCode);
        Assert.Equal("Identity operation failed.", captured?.Title);
        Assert.Equal(new[] { "Password is weak." }, Assert.IsAssignableFrom<IReadOnlyCollection<string>>(captured!.Extensions["errors"]));
    }

    [Fact]
    public async Task TryHandleAsync_IgnoresUnrelatedExceptions()
    {
        var service = new Mock<IProblemDetailsService>();
        var handler = new IdentityOperationExceptionHandler(service.Object);

        var handled = await handler.TryHandleAsync(CreateContext(), new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.False(handled);
        service.Verify(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()), Times.Never);
    }
}
