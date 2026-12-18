using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Commands.CreateTags;

/// <summary>Bulk create: a list of tag names, skip-existing + de-duplicated (idempotent).</summary>
public sealed record CreateTagsCommand(IReadOnlyList<string> Names)
    : IRequest<Result>, ITransactional;
