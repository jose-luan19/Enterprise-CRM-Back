using System.Security.Claims;
using Infrastructure.Auditing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;
using Moq;

namespace UnitTests.Infrastructure.Auditing;

public sealed class RequestAuditMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_PreservesValidCorrelationAndAuditsAuthenticatedActor()
    {
        var correlationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var httpContext = CreateContext(new Claim(ClaimTypes.NameIdentifier, userId.ToString()));
        httpContext.Request.Headers["X-Correlation-ID"] = correlationId.ToString("D");
        httpContext.Request.Method = "POST";
        httpContext.Request.Path = "/customers";
        var audit = new RequestAuditContext();
        var middleware = new RequestAuditMiddleware(context =>
        {
            context.Response.StatusCode = StatusCodes.Status201Created;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(httpContext, audit, Mock.Of<ILogger<RequestAuditMiddleware>>());

        Assert.Equal(correlationId, audit.CorrelationId);
        Assert.Equal(userId, audit.ActorUserId);
        Assert.Equal("POST", audit.Method);
        Assert.Equal("/customers", audit.Route);
        Assert.Equal(StatusCodes.Status201Created, audit.StatusCode);
        Assert.NotNull(audit.DurationMilliseconds);
        Assert.Equal(correlationId.ToString("D"), httpContext.Response.Headers["X-Correlation-ID"].ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task InvokeAsync_ReplacesInvalidCorrelationId(string suppliedValue)
    {
        var httpContext = CreateContext();
        httpContext.Request.Headers["X-Correlation-ID"] = suppliedValue;
        httpContext.Request.Path = "/health";
        var audit = new RequestAuditContext();
        var middleware = new RequestAuditMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(httpContext, audit, Mock.Of<ILogger<RequestAuditMiddleware>>());

        Assert.NotNull(audit.CorrelationId);
        Assert.NotEqual(Guid.Empty, audit.CorrelationId);
        Assert.Equal(audit.CorrelationId.Value.ToString("D"), httpContext.Response.Headers["X-Correlation-ID"].ToString());
        Assert.Equal("/health", audit.Route);
    }

    [Fact]
    public async Task InvokeAsync_UsesSubjectClaimAndRouteEndpoint()
    {
        var userId = Guid.NewGuid();
        var httpContext = CreateContext(new Claim("sub", userId.ToString()));
        httpContext.SetEndpoint(new RouteEndpoint(
            _ => Task.CompletedTask,
            RoutePatternFactory.Parse("/organizations/{organizationId}"),
            0,
            EndpointMetadataCollection.Empty,
            "organization endpoint"));
        var audit = new RequestAuditContext();
        var middleware = new RequestAuditMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(httpContext, audit, Mock.Of<ILogger<RequestAuditMiddleware>>());

        Assert.Equal(userId, audit.ActorUserId);
        Assert.Equal("/organizations/{organizationId}", audit.Route);
    }

    [Fact]
    public async Task InvokeAsync_CompletesAuditAndRethrowsWhenDownstreamFails()
    {
        var httpContext = CreateContext();
        var audit = new RequestAuditContext();
        var middleware = new RequestAuditMiddleware(_ => throw new InvalidOperationException("downstream failed"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            middleware.InvokeAsync(httpContext, audit, Mock.Of<ILogger<RequestAuditMiddleware>>()));

        Assert.Equal("downstream failed", exception.Message);
        Assert.Equal(StatusCodes.Status200OK, audit.StatusCode);
        Assert.NotNull(audit.DurationMilliseconds);
    }

    private static DefaultHttpContext CreateContext(params Claim[] claims)
    {
        var context = new DefaultHttpContext();
        if (claims.Length > 0)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }

        return context;
    }
}
