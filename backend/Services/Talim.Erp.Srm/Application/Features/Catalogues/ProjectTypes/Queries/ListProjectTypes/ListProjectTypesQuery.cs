using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Queries.ListProjectTypes;

public sealed record ListProjectTypesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<ProjectTypeDto>>>;
