using Application.Models.User;

namespace Application.Interfaces;

public interface ICurrentActorService
{
    OperationActor GetRequiredActor();
    IDisposable UseSystemActor();
}
