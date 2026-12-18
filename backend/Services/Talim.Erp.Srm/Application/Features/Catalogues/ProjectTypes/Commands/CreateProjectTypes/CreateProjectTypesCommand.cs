using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Commands.CreateProjectTypes;

/// <summary>Bulk create: a list of project-type names, skip-existing + de-duplicated (idempotent).</summary>
public sealed record CreateProjectTypesCommand(IReadOnlyList<string> Names)
    : IRequest<Result>, ITransactional;
