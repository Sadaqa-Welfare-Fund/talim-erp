using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerTags;

/// <summary>
/// Replaces a partner's tag set and nothing else — the write behind the details tags card. Tags move through their
/// own endpoint so the card never resends the whole record, where the profile echo would carry bank accounts, countries and program areas, any of which the full-replace update would clear if the echo were stale or partial. <c>TagIds</c> is the complete new
/// set: an empty or absent list clears it.
/// </summary>
public sealed record SetPartnerTagsCommand(Guid Id, IReadOnlyList<Guid>? TagIds)
    : IRequest<Result<PartnerDto>>, ITransactional;
