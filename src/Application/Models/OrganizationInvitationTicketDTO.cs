using Domain.Entities;

namespace Application.Models;

public sealed record OrganizationInvitationTicketDTO(OrganizationInvitation Invitation, string Token);
