using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.GetProject;

public sealed record GetProjectQuery(Guid Id) : IRequest<Result<ProjectDto>>;
