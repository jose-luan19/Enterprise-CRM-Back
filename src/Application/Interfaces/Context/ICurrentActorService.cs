using Application.Models.User;

namespace Application.Interfaces.Context;

public interface ICurrentActorService
{
    OperationActorDTO GetRequiredActor();
    IDisposable UseSystemActor();
    IDisposable UseUserActor(Guid userId);
}
