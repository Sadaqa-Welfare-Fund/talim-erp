using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

// The wire item and the command item deliberately share a name — they are the same shape addressed to
// different audiences, and AGENTS.md §3 has the slice own its own. Aliased rather than renamed so neither side
// is bent to avoid a collision that exists only in this file, the one place both are in scope.
using CommandContactItem = Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact.CreateContactItem;

namespace Talim.Erp.Srm.Api.Endpoints.Contacts;

public sealed class CreateContactEndpoint(IMediator mediator)
    : Endpoint<CreateContactRequest,
        Results<Created<IReadOnlyList<ContactResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(ContactApiRoutes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Contacts.Manage));
        Tags("Contacts");
        Summary(s => s.Summary =
            "Creates one or more contacts, all or nothing: either every entry in the request is created or " +
            "none is, and a refusal names the entry that caused it. A request carrying one contact takes the " +
            "same shape and follows the same rules as one carrying several.");
    }

    public override async Task<
            Results<Created<IReadOnlyList<ContactResponse>>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(CreateContactRequest req, CancellationToken ct)
    {
        // The wire item is translated to the command's own, rather than handed over: the slice owns its
        // inbound shape (AGENTS.md §3), so the two are free to diverge without dragging each other along. A
        // null Contacts is left null for the validator to refuse, not silently turned into an empty batch.
        var command = new CreateContactCommand(
            req.Contacts?
                .Select(c => new CommandContactItem(
                    c.Name,
                    c.ContactType,
                    c.Email,
                    c.Phone,
                    c.CountryId,
                    c.CityId,
                    c.JobTitle,
                    c.Whatsapp,
                    c.EmergencyContact,
                    c.PreferredChannel,
                    c.LanguageIds,
                    c.AdditionalEmails,
                    c.AdditionalPhones,
                    c.PartnerId,
                    c.TagIds))
                .ToList()!);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            // The location is the contacts collection, not any one contact: a batch has no single contact to
            // point a Location header at, and this matches the ratings endpoint's same choice for the same
            // reason.
            ResultStatus.Ok => TypedResults.Created(
                ContactApiRoutes.Base,
                (IReadOnlyList<ContactResponse>)result.Value.Select(ContactMappers.ToResponse).ToList()),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
