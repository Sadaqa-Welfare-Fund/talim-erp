using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Queries.GetProjectType;

public sealed record GetProjectTypeQuery(Guid Id) : IRequest<Result<ProjectTypeDto>>;
