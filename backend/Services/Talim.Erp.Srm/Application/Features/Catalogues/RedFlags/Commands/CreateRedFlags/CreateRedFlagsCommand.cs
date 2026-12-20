using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Commands.CreateRedFlags;

/// <summary>Bulk create: a list of red-flag names, skip-existing + de-duplicated (idempotent).</summary>
public sealed record CreateRedFlagsCommand(IReadOnlyList<string> Names)
    : IRequest<Result>, ITransactional;
