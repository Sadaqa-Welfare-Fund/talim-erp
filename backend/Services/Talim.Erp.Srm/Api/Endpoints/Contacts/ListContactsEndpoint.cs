using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContacts;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Contacts;

public sealed class ListContactsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PagedResponse<ContactListItemResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(ContactApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Contacts.Read));
        Tags("Contacts");
        Summary(s => s.Summary =
            "Lists contacts (paged), filtered by search, isActive, contact type, countries, languages, partner and tags. "
            + "languageIds and tagIds narrow (contacts speaking every language, carrying every tag); "
            + "countryIds widens (contacts in any of them).");
    }

    public override async Task<Results<Ok<PagedResponse<ContactListItemResponse>>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        // Catalogue filters bind from repeated keys (?languageIds=a&languageIds=b) or one comma-separated
        // value; both work. A malformed id is rejected by the binder before reaching here.
        var query = new ListContactsQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            Query<string?>("search", isRequired: false),
            Query<bool?>("isActive", isRequired: false),
            Query<string?>("contactType", isRequired: false),
            CatalogueIds("countryIds"),
            CatalogueIds("languageIds"),
            Query<Guid?>("partnerId", isRequired: false),
            CatalogueIds("tagIds"));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<ContactListItemResponse>(
                result.Value.Items.Select(ContactMappers.ToListItemResponse).ToList(),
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
