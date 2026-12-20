using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerPrimaryContact;

/// <summary>
/// Sets a partner's primary contact, or clears it when <c>ContactId</c> is null. A supplied contact is enforced to
/// belong to this partner (an unlinked contact is adopted; a foreign one is rejected). A null clears the marker
/// without unlinking any contact.
/// </summary>
public sealed record SetPartnerPrimaryContactCommand(Guid PartnerId, Guid? ContactId)
    : IRequest<Result<PartnerDto>>, ITransactional;
