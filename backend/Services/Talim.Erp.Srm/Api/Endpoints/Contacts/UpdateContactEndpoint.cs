using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Contacts;

public sealed class UpdateContactEndpoint(IMediator mediator)
    : Endpoint<UpdateContactRequest, Results<Ok<ContactResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(ContactApiRoutes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Contacts.Manage));
        Tags("Contacts");
        Summary(s => s.Summary =
            "Replaces a contact in full. The lifecycle status lives on PUT /api/contacts/{id}/status.");
    }

    public override async Task<Results<Ok<ContactResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateContactRequest req, CancellationToken ct)
    {
        var command = new UpdateContactCommand(
            Route<Guid>("id"),
            req.Name,
            req.PreferredChannel,
            req.ContactType,
            req.Email,
            req.Phone,
            req.CountryId,
            req.CityId,
            req.JobTitle,
            req.Whatsapp,
            req.EmergencyContact,
            req.LanguageIds,
            req.AdditionalEmails,
            req.AdditionalPhones,
            req.PartnerId,
            req.TagIds);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ContactMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
