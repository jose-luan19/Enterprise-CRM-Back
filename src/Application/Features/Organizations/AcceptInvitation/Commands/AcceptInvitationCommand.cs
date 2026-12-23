using System;
using System.Collections.Generic;
using System.Text;
using Application.Models.Organizations;
using MediatR;

namespace Application.Features.Organizations.AcceptInvitation.Commands;

public sealed record AcceptInvitationCommand(
    string Token,
    string? FirstName,
    string? LastName,
    string? Password) : IRequest<InvitationAcceptanceResult>;
