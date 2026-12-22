using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Auditing;

public sealed class RequestAuditMiddleware(RequestDelegate next)
{
    private const string CorrelationIdHeader = "X-Correlation-ID";

    public async Task InvokeAsync(
        HttpContext context,
        RequestAuditContext auditContext,
        ILogger<RequestAuditMiddleware> logger)
    {
        var correlationId = Guid.TryParse(
            context.Request.Headers[CorrelationIdHeader].ToString(), out var suppliedCorrelationId) &&
                            suppliedCorrelationId != Guid.Empty
            ? suppliedCorrelationId
            : Guid.NewGuid();
        var actorUserId = GetActorUserId(context.User);
        var route = context.GetEndpoint() is RouteEndpoint routeEndpoint &&
                    !string.IsNullOrWhiteSpace(routeEndpoint.RoutePattern.RawText)
            ? routeEndpoint.RoutePattern.RawText
            : context.Request.Path.Value ?? "/";
        var correlationIdValue = correlationId.ToString("D");

        auditContext.Begin(correlationId, actorUserId, context.Request.Method, route);
        context.Response.Headers[CorrelationIdHeader] = correlationIdValue;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationIdHeader] = correlationIdValue;
            return Task.CompletedTask;
        });

        var startedAt = Stopwatch.GetTimestamp();
        try
        {
            await next(context);

        }
        finally
        {
            var durationMilliseconds = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
            auditContext.Complete(context.Response.StatusCode, durationMilliseconds);
            logger.LogInformation(
                "HTTP {Method} {Route} completed with status {StatusCode} in {DurationMilliseconds}ms; CorrelationId={CorrelationId}; ActorUserId={ActorUserId}",
                auditContext.Method,
                auditContext.Route,
                auditContext.StatusCode,
                auditContext.DurationMilliseconds,
                correlationId,
                auditContext.ActorUserId);
        }
    }

    private static Guid? GetActorUserId(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userIdValue = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");

        return Guid.TryParse(userIdValue, out var userId) && userId != Guid.Empty
            ? userId
            : null;
    }
}
