using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.ListProjects;

/// <summary>The project list query. The id filters widen (membership, OR): a project has exactly one of each.
/// <c>TagIds</c> narrows (AND): a project carries many tags, so each one named must be carried.</summary>
public sealed record ListProjectsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    string? Priority = null,
    IReadOnlyList<Guid>? CampaignIds = null,
    IReadOnlyList<Guid>? PartnerIds = null,
    IReadOnlyList<Guid>? CountryIds = null,
    IReadOnlyList<Guid>? ProjectTypeIds = null,
    DateOnly? From = null,
    DateOnly? To = null,
    IReadOnlyList<Guid>? TagIds = null) : IRequest<Result<PaginationResult<ProjectListItemDto>>>;
