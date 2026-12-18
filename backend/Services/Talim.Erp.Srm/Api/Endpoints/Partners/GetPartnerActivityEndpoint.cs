using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartnerActivity;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class GetPartnerActivityEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PagedResponse<PartnerActivityLogResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(PartnerApiRoutes.Activity);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Read));
        Tags("Partners");
        Summary(s => s.Summary = "Lists a partner's activity log (paged, newest first).");
    }

    public override async Task<Results<Ok<PagedResponse<PartnerActivityLogResponse>>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var query = new ListPartnerActivityQuery(
            Route<Guid>("id"),
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20);

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<PartnerActivityLogResponse>(
                result.Value.Items
                    .Select(dto => new PartnerActivityLogResponse(
                        dto.Id, dto.Action, dto.Description, dto.OccurredOnUtc,
                        dto.Actor is { } actor ? new UserRefResponse(actor.Id, actor.Name) : null,
                        dto.CreatedBy))
                    .ToList(),
                result.Value.PageNumber,
                result.Value.PageSize,
                result.Value.TotalCount,
                result.Value.TotalPages)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
