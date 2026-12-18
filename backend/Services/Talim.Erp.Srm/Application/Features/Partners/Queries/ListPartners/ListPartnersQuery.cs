using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartners;

/// <summary>
/// The partner list query. Catalogue filters carry ids and AND within themselves — supplying two country ids
/// asks for a partner operating in both, and <c>TagIds</c> likewise asks for a partner carrying every tag — except <c>PartnerTypeIds</c>, which is membership: a partner has
/// exactly one type, so ANDing types matches nothing.
/// <para>
/// Program areas are two filters, not one: <c>ServedProgramAreaIds</c> is the partner's own claim,
/// <c>JudgedProgramAreaIds</c> is our assessment of it.
/// </para>
/// </summary>
public sealed record ListPartnersQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    string? RiskLevel = null,
    bool? MouSigned = null,
    bool? ApprovedForNewProjects = null,
    IReadOnlyList<Guid>? CountryIds = null,
    IReadOnlyList<Guid>? LanguageIds = null,
    IReadOnlyList<Guid>? ServedProgramAreaIds = null,
    IReadOnlyList<Guid>? JudgedProgramAreaIds = null,
    IReadOnlyList<Guid>? RedFlagIds = null,
    IReadOnlyList<Guid>? PartnerTypeIds = null,
    string? SortBy = null,
    string? SortDirection = null,
    IReadOnlyList<Guid>? TagIds = null)
    : IRequest<Result<PaginationResult<PartnerListItemDto>>>;
