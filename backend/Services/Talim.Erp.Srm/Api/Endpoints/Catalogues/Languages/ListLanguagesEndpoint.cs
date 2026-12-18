using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Queries.ListLanguages;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Languages;

public sealed class ListLanguagesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<LanguageResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.Languages.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Lists languages, optionally filtered to active only.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<LanguageResponse>>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new ListLanguagesQuery(Query<bool?>("activeOnly", isRequired: false)), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<LanguageResponse>>(
                result.Value.Select(LanguageMappers.ToResponse).ToList()),
            _ => result.ToProblem(),
        };
    }
}
