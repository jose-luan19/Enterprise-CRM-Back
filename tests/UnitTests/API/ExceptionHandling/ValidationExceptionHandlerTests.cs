using Enterprise_CRM_Back.ExceptionHandling;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace UnitTests.API.ExceptionHandling;

public sealed class ValidationExceptionHandlerTests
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
    public async Task TryHandleAsync_WritesGroupedErrorsAndBadRequestStatus()
    {
        var service = CreateProblemDetailsService();
        ProblemDetails? captured = null;
        service.Setup(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(context => captured = context.ProblemDetails)
            .Returns(new ValueTask<bool>(true));
        var handler = new ValidationExceptionHandler(service.Object);
        var exception = new ValidationException([
            new ValidationFailure("Email", "Email is required."),
            new ValidationFailure("Email", "Invalid email format."),
        ]);
        var httpContext = CreateContext();

        var handled = await handler.TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, httpContext.Response.StatusCode);
        Assert.Equal("Validation failed.", captured?.Title);
        var errors = Assert.IsType<Dictionary<string, string[]>>(captured!.Extensions["errors"]);
        Assert.Equal(2, errors["Email"].Length);
    }

    [Fact]
    public async Task TryHandleAsync_IgnoresUnrelatedExceptions()
    {
        var service = CreateProblemDetailsService();
        var handler = new ValidationExceptionHandler(service.Object);

        var handled = await handler.TryHandleAsync(CreateContext(), new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.False(handled);
        service.Verify(item => item.TryWriteAsync(It.IsAny<ProblemDetailsContext>()), Times.Never);
    }
}
