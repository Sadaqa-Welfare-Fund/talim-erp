using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactTags;

/// <summary>
/// Replaces a contact's tag set and nothing else — the write behind the details tags card. Tags move through their
/// own endpoint so the card never has to resend the whole profile, where a stale or partial echo of an unrelated
/// field (languages, channels) would be cleared by the full-replace update. <c>TagIds</c> is the complete new set:
/// an empty or absent list clears it.
/// </summary>
public sealed record SetContactTagsCommand(Guid Id, IReadOnlyList<Guid>? TagIds)
    : IRequest<Result<ContactDto>>, ITransactional;
