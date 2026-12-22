using System.Security.Claims;
using Application.Interfaces.Services;
using Application.Models.User;
using Domain.Enums;
using Microsoft.AspNetCore.Http;

namespace Infrastructure.Identity.Services.HttpContext;

public sealed class HttpContextCurrentActorService : ICurrentActorService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AsyncLocal<OperationActorDTO?> _explicitActor = new();

    public HttpContextCurrentActorService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public OperationActorDTO GetRequiredActor()
    {
        if (_explicitActor.Value is { } explicitActor)
        {
            return explicitActor;
        }

        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            throw new InvalidOperationException(
                "A deletion requires an authenticated user or an explicitly declared system actor.");
        }

        var userIdValue = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue("sub");

        if (!Guid.TryParse(userIdValue, out var userId) || userId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "The authenticated user does not have a valid GUID identifier for audit logging.");
        }

        return new OperationActorDTO(AuditActorTypesEnum.User, userId);
    }

    public IDisposable UseSystemActor()
    {
        var previousActor = _explicitActor.Value;
        _explicitActor.Value = new OperationActorDTO(AuditActorTypesEnum.System, null);
        return new ActorScope(_explicitActor, previousActor);
    }

    public IDisposable UseUserActor(Guid userId)
    {
        var previousActor = _explicitActor.Value;

        _explicitActor.Value = new OperationActorDTO(
            AuditActorTypesEnum.User,
            userId);

        return new ActorScope(_explicitActor, previousActor);
    }

    private sealed class ActorScope : IDisposable
    {
        private readonly AsyncLocal<OperationActorDTO?> _actor;
        private readonly OperationActorDTO? _previousActor;
        private bool _disposed;

        public ActorScope(AsyncLocal<OperationActorDTO?> actor, OperationActorDTO? previousActor)
        {
            _actor = actor;
            _previousActor = previousActor;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _actor.Value = _previousActor;
            _disposed = true;
        }

    }
}
