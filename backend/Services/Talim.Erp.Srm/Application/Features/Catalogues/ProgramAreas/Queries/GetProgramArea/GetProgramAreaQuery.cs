using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Queries.GetProgramArea;

public sealed record GetProgramAreaQuery(Guid Id) : IRequest<Result<ProgramAreaDto>>;
