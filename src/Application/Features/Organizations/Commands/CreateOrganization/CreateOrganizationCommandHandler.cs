using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;

namespace Application.Features.Organizations.Commands.CreateOrganization;

public sealed class CreateOrganizationCommandHandler
    : IRequestHandler<CreateOrganizationCommand, Organization>
{
    private readonly IOrganizationOnboardingService _onboardingService;

    public CreateOrganizationCommandHandler(IOrganizationOnboardingService onboardingService)
    {
        _onboardingService = onboardingService;
    }

    public Task<Organization> Handle(
        CreateOrganizationCommand request,
        CancellationToken cancellationToken) =>
        _onboardingService.CreateOrganizationAsync(
            request.OwnerUserId,
            request.Name,
            request.Document,
            request.Slug,
            cancellationToken);
}
