using Domain.Entities;

namespace Application.Models;

public sealed record OrganizationInvitationTicket(OrganizationInvitation Invitation, string Token);
