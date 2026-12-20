using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectLifecycle;

/// <summary>A project's lifecycle — its status transitions, oldest first — for the detail page's stepper.</summary>
public sealed record GetProjectLifecycleQuery(Guid ProjectId) : IRequest<Result<ProjectLifecycleDto>>;
