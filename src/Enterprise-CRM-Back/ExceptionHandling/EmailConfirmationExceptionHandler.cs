using Application.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Enterprise_CRM_Back.ExceptionHandling;

public sealed class EmailConfirmationExceptionHandler(ILogger<EmailConfirmationExceptionHandler> logger, IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not EmailConfirmationException confirmationException)
            return false;

        logger.LogWarning("Email confirmation failed for {Method} {Path}. TraceId: {TraceId}. Reason: {Message}", 
            httpContext.Request.Method, httpContext.Request.Path, httpContext.TraceIdentifier, exception.Message);

        var problemDetails = new ProblemDetails
        {
            Status = confirmationException.StatusCode,
            Title = "Email confirmation failed.",
            Detail = confirmationException.Message,
            Instance = httpContext.Request.Path
        };

        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;
        problemDetails.Extensions["method"] = httpContext.Request.Method;

        httpContext.Response.StatusCode = confirmationException.StatusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        });
    }
}
