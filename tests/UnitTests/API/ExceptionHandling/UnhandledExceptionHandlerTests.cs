using Enterprise_CRM_Back.ExceptionHandling;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace UnitTests.API.ExceptionHandling;

public sealed class UnhandledExceptionHandlerTests
{
    private static DefaultHttpContext CreateContext() => new()
    {
        Request = { Method = "POST", Path = "/Authentication/register" }
    };

    private static Mock<IProblemDetailsService> CreateProblemDetailsService(bool result = true)
    {
        var service = new Mock<IProblemDetailsService>();
        service.Setup(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Returns(new ValueTask<bool>(result));
        return service;
    }

    [Fact]
    public async Task TryHandleAsync_WritesServerProblemThroughProblemDetailsService()
    {
        var service = CreateProblemDetailsService();
        ProblemDetails? captured = null;
        service.Setup(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(context => captured = context.ProblemDetails)
            .Returns(new ValueTask<bool>(true));
        var handler = new UnhandledExceptionHandler(NullLogger<UnhandledExceptionHandler>.Instance, service.Object);
        var httpContext = CreateContext();
        httpContext.TraceIdentifier = "trace-unhandled";

        var handled = await handler.TryHandleAsync(httpContext, new Exception("internal"), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);
        Assert.Equal("An unexpected error occurred.", captured?.Title);
        Assert.Equal("/Authentication/register", captured?.Instance);
        Assert.Equal("trace-unhandled", captured?.Extensions["traceId"]);
        Assert.Equal("POST", captured?.Extensions["method"]);
    }

    [Fact]
    public async Task TryHandleAsync_FallsBackToJsonWhenProblemDetailsWriterDeclines()
    {
        var handler = new UnhandledExceptionHandler(NullLogger<UnhandledExceptionHandler>.Instance, CreateProblemDetailsService(false).Object);
        var httpContext = CreateContext();
        await using var body = new MemoryStream();
        httpContext.Response.Body = body;

        var handled = await handler.TryHandleAsync(httpContext, new Exception("internal"), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);
        Assert.StartsWith("application/json", httpContext.Response.ContentType);
        Assert.True(body.Length > 0);
    }
}
