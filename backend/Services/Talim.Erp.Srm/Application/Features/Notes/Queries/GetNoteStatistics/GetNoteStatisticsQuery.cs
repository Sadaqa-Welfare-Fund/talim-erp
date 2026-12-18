using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Notes.Queries.GetNoteStatistics;

/// <summary>
/// The note statistics query. It carries nothing: statistics describe the module's whole set, so there is no
/// filter, no page and no sort, and every caller gets the same answer.
/// </summary>
public sealed record GetNoteStatisticsQuery : IRequest<Result<NoteStatisticsDto>>;
