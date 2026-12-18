using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Commands.CreateTaskTypes;

/// <summary>Bulk create: a list of task-type names, skip-existing + de-duplicated (idempotent).</summary>
public sealed record CreateTaskTypesCommand(IReadOnlyList<string> Names)
    : IRequest<Result>, ITransactional;
