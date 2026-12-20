using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Commands.CreateProgramAreas;

/// <summary>One program area to create.</summary>
public sealed record CreateProgramAreaInput(string Name, string? Description);

/// <summary>Bulk create: a list of program areas, skip-existing + de-duplicated by name (idempotent).</summary>
public sealed record CreateProgramAreasCommand(IReadOnlyList<CreateProgramAreaInput> Items)
    : IRequest<Result>, ITransactional;
