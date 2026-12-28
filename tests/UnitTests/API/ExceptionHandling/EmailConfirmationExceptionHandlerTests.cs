using Application.Exceptions;
using Enterprise_CRM_Back.ExceptionHandling;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace UnitTests.API.ExceptionHandling;

public sealed class EmailConfirmationExceptionHandlerTests
{
    private static DefaultHttpContext CreateContext() => new()
    {
        Request = { Method = "POST", Path = "/Authentication/register" }
    };

    [Fact]
    public async Task TryHandleAsync_EmitsConfiguredStatusAndRequestContext()
    {
        var service = new Mock<IProblemDetailsService>();
        ProblemDetails? captured = null;
        service.Setup(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(context => captured = context.ProblemDetails)
            .Returns(new ValueTask<bool>(true));
        var handler = new EmailConfirmationExceptionHandler(NullLogger<EmailConfirmationExceptionHandler>.Instance, service.Object);
        var httpContext = CreateContext();
        httpContext.TraceIdentifier = "trace-test";

        var handled = await handler.TryHandleAsync(httpContext, new EmailConfirmationException("Expired", 410), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(410, httpContext.Response.StatusCode);
        Assert.Equal("/Authentication/register", captured?.Instance);
        Assert.Equal("Expired", captured?.Detail);
        Assert.Equal("trace-test", captured?.Extensions["traceId"]);
        Assert.Equal("POST", captured?.Extensions["method"]);
    }

    [Fact]
    public async Task TryHandleAsync_IgnoresUnrelatedExceptions()
    {
        var service = new Mock<IProblemDetailsService>();
        var handler = new EmailConfirmationExceptionHandler(NullLogger<EmailConfirmationExceptionHandler>.Instance, service.Object);

        var handled = await handler.TryHandleAsync(CreateContext(), new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.False(handled);
        service.Verify(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()), Times.Never);
    }
}
