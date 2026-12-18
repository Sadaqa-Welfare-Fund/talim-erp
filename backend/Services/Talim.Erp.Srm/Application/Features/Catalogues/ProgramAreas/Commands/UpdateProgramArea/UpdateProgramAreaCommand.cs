using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Commands.UpdateProgramArea;

public sealed record UpdateProgramAreaCommand(Guid Id, string Name, string? Description, bool IsActive)
    : IRequest<Result<ProgramAreaDto>>, ITransactional;
