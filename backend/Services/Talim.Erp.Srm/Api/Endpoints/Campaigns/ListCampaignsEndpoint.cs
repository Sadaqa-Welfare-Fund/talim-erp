using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaigns;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Campaigns;

public sealed class ListCampaignsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PagedResponse<CampaignListItemResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CampaignApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Campaigns.Read));
        Tags("Campaigns");
        Summary(s => s.Summary =
            "Lists campaigns (paged), filtered by search, status, campaign types, tags and a date-overlap window. "
            + "campaignTypeIds widens (campaigns of any of them); tagIds narrows (campaigns carrying every one); "
            + "archived rows are hidden unless includeArchived=true.");
    }

    public override async Task<Results<Ok<PagedResponse<CampaignListItemResponse>>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        // Dates, not instants — whole UTC days, per `list-date-windows`. Bound explicitly because the
        // framework binder maps an unparseable value to null, which for a filter drops the bound entirely.
        var dates = new DateOnlyQueryBinder(HttpContext);
        var from = dates.Bind("from");
        var to = dates.Bind("to");
        if (dates.HasErrors)
        {
            return dates.ToValidationProblem();
        }

        // Catalogue filters bind from repeated keys (?campaignTypeIds=a&campaignTypeIds=b) or one
        // comma-separated value; both work. A malformed id is rejected by the binder before reaching here.
        var query = new ListCampaignsQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            Query<string?>("search", isRequired: false),
            Query<string?>("status", isRequired: false),
            CatalogueIds("campaignTypeIds"),
            from,
            to,
            Query<bool?>("includeArchived", isRequired: false) ?? false,
            CatalogueIds("tagIds"));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<CampaignListItemResponse>(
                result.Value.Items.Select(CampaignMappers.ToListItemResponse).ToList(),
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
