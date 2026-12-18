using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Commands.UpdateProjectType;

public sealed record UpdateProjectTypeCommand(Guid Id, string Name, bool IsActive)
    : IRequest<Result<ProjectTypeDto>>, ITransactional;
