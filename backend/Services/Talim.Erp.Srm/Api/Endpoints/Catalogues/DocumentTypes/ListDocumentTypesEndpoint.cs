using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Queries.ListDocumentTypes;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.DocumentTypes;

public sealed class ListDocumentTypesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<DocumentTypeResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.DocumentTypes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Lists document types, optionally filtered to active only.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<DocumentTypeResponse>>, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ListDocumentTypesQuery(Query<bool?>("activeOnly", isRequired: false)), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<DocumentTypeResponse>>(
                result.Value.Select(DocumentTypeMappers.ToResponse).ToList()),
            _ => result.ToProblem(),
        };
    }
}
