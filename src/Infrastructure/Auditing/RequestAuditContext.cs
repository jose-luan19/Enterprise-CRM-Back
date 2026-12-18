namespace Infrastructure.Auditing;

public sealed class RequestAuditContext
{
    public Guid? CorrelationId { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public string Method { get; private set; } = string.Empty;
    public string Route { get; private set; } = string.Empty;
    public int? StatusCode { get; private set; }
    public double? DurationMilliseconds { get; private set; }

    public void Begin(Guid correlationId, Guid? actorUserId, string method, string route)
    {
        CorrelationId = correlationId;
        ActorUserId = actorUserId;
        Method = method;
        Route = route;
        StatusCode = null;
        DurationMilliseconds = null;
    }

    public void Complete(int statusCode, double durationMilliseconds)
    {
        StatusCode = statusCode;
        DurationMilliseconds = durationMilliseconds;
    }
}
