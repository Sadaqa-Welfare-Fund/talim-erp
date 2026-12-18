using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.GetContactStatistics;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Contacts;

public sealed class GetContactStatisticsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<ContactStatisticsResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(ContactApiRoutes.Statistics);
        Policies(PermissionPolicy.For(SrmPermissions.Contacts.Read));
        Tags("Contacts");
        Summary(s => s.Summary =
            "Contact counts across every contact: the total, five scalars (active, linked to a partner, marked "
            + "primary, WhatsApp reachable, emergency contact on file), three partitions (contact type, preferred "
            + "channel, country) and the language tally. There is no status breakdown — a contact's activity is a "
            + "boolean, reported as `active`. A byX partition sums to the total; withLanguage does not. Takes no "
            + "parameters; filters and paging sent anyway are ignored, not rejected.");
    }

    public override async Task<Results<Ok<ContactStatisticsResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetContactStatisticsQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ContactMappers.ToStatisticsResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
