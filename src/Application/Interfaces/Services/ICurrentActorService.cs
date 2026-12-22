using Application.Models.User;

namespace Application.Interfaces.Services;

public interface ICurrentActorService
{
    OperationActorDTO GetRequiredActor();
    IDisposable UseSystemActor();
    IDisposable UseUserActor(Guid userId);
}
