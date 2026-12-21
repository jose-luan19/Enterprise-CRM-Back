using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Enterprise_CRM_Back.Controllers.Base;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public abstract class BaseApiController(ISender sender) : ControllerBase
{
    protected async Task<TResponse> Send<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        return await sender.Send(request, cancellationToken);
    }

    protected async Task Send(
        IRequest request,
        CancellationToken cancellationToken = default)
    {
        await sender.Send(request, cancellationToken);
    }
}
