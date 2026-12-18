using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectTags;

/// <summary>
/// Replaces a project's tag set and nothing else — the write behind the details tags card. Tags move through their
/// own endpoint so the card never resends the whole record, where a stale or partial echo of an unrelated field (partner, dates, manager) would be overwritten by the full-replace update. <c>TagIds</c> is the complete new
/// set: an empty or absent list clears it.
/// </summary>
public sealed record SetProjectTagsCommand(Guid Id, IReadOnlyList<Guid>? TagIds)
    : IRequest<Result<ProjectDto>>, ITransactional;
