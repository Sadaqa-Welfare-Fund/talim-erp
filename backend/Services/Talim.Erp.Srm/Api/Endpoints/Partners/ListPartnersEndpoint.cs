using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartners;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class ListPartnersEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PagedResponse<PartnerListItemResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(PartnerApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Read));
        Tags("Partners");
        Summary(s => s.Summary =
            "Lists partners (paged), filtered by search, status, risk level, MoU, new-project approval and " +
            "catalogue references and tags (a partner must carry every tag named). Sortable by `name` or `assessmentScore` with `sortDirection=asc|desc`; an " +
            "unrecognised field falls back to name ascending rather than failing. Partners with no assessment " +
            "score sort last in BOTH directions — absent is not a low score, and a descending list would " +
            "otherwise open with every partner nobody has rated.");
    }

    public override async Task<Results<Ok<PagedResponse<PartnerListItemResponse>>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        // Catalogue filters bind from repeated keys (?countryIds=a&countryIds=b) or one comma-separated value;
        // both work. A malformed id is rejected by the binder before reaching here.
        var query = new ListPartnersQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            Query<string?>("search", isRequired: false),
            Query<string?>("status", isRequired: false),
            Query<string?>("riskLevel", isRequired: false),
            Query<bool?>("mouSigned", isRequired: false),
            Query<bool?>("approvedForNewProjects", isRequired: false),
            CatalogueIds("countryIds"),
            CatalogueIds("languageIds"),
            CatalogueIds("servedProgramAreaIds"),
            CatalogueIds("judgedProgramAreaIds"),
            CatalogueIds("redFlagIds"),
            CatalogueIds("partnerTypeIds"),
            Query<string?>("sortBy", isRequired: false),
            Query<string?>("sortDirection", isRequired: false),
            CatalogueIds("tagIds"));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<PartnerListItemResponse>(
                result.Value.Items.Select(PartnerMappers.ToListItemResponse).ToList(),
                result.Value.PageNumber,
                result.Value.PageSize,
                result.Value.TotalCount,
                result.Value.TotalPages)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }

    private IReadOnlyList<Guid>? CatalogueIds(string name) =>
        Query<IEnumerable<Guid>>(name, isRequired: false)?.ToList();
}
