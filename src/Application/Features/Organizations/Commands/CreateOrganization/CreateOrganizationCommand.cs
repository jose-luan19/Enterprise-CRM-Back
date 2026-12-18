using Domain.Entities;
using MediatR;

namespace Application.Features.Organizations.Commands.CreateOrganization;

public sealed record CreateOrganizationCommand(
    Guid OwnerUserId,
    string Name,
    string Document,
    string? Slug) : IRequest<Organization>;
