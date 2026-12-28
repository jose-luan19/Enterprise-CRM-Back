using Application.Exceptions;
using Enterprise_CRM_Back.ExceptionHandling;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace UnitTests.API.ExceptionHandling;

public sealed class BusinessConflictExceptionHandlerTests
{
    private static DefaultHttpContext CreateContext() => new()
    {
        Request = { Method = "POST", Path = "/Authentication/register" }
    };

    private static Mock<IProblemDetailsService> CreateProblemDetailsService(bool result)
    {
        var service = new Mock<IProblemDetailsService>();
        service.Setup(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Returns(new ValueTask<bool>(result));
        return service;
    }

    [Fact]
    public async Task TryHandleAsync_WritesConflictAndReturnsWriterResult()
    {
        var service = CreateProblemDetailsService(false);
        ProblemDetails? captured = null;
        service.Setup(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(context => captured = context.ProblemDetails)
            .Returns(new ValueTask<bool>(false));
        var handler = new BusinessConflictExceptionHandler(service.Object);
        var httpContext = CreateContext();

        var handled = await handler.TryHandleAsync(httpContext, new BusinessConflictException("already exists"), TestContext.Current.CancellationToken);

        Assert.False(handled);
        Assert.Equal(StatusCodes.Status409Conflict, httpContext.Response.StatusCode);
        Assert.Equal("already exists", captured?.Detail);
        Assert.Equal("Conflict", captured?.Title);
        Assert.Equal(StatusCodes.Status409Conflict, captured?.Status);
    }

    [Fact]
    public async Task TryHandleAsync_IgnoresUnrelatedExceptions()
    {
        var service = CreateProblemDetailsService(true);
        var handler = new BusinessConflictExceptionHandler(service.Object);
        var httpContext = CreateContext();

        var handled = await handler.TryHandleAsync(httpContext, new InvalidOperationException("not a conflict"), TestContext.Current.CancellationToken);

        Assert.False(handled);
        service.Verify(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()), Times.Never);
    }
}
