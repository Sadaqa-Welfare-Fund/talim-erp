using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Queries.ListTaskTypes;

public sealed record ListTaskTypesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<TaskTypeDto>>>;
