using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Queries.ListProgramAreas;

public sealed record ListProgramAreasQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<ProgramAreaDto>>>;
