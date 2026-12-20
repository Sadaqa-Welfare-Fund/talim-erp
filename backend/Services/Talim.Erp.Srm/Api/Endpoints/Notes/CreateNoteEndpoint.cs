using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Notes;

public sealed class CreateNoteEndpoint(
    IMediator mediator, ICurrentUserContext currentUser, ICurrentUserPermissions permissions)
    : Endpoint<CreateNoteRequest, Results<Created<NoteResponse>, ValidationProblem, ProblemHttpResult, ForbidHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly ICurrentUserPermissions _permissions = permissions;

    public override void Configure()
    {
        Post(NoteApiRoutes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Notes.Manage));
        Tags("Notes");
        Summary(s => s.Summary = "Writes a note (append-only — there is no edit).");
    }

    public override async Task<Results<Created<NoteResponse>, ValidationProblem, ProblemHttpResult, ForbidHttpResult>> ExecuteAsync(
        CreateNoteRequest req, CancellationToken ct)
    {
        // Attaching documents needs a document permission on top of notes.manage: the note read would otherwise
        // expose titles and downloads of files the caller cannot otherwise see. Asked only when ids are sent, so
        // a plain note write is unchanged.
        if (req.DocumentIds is { Count: > 0 } && !await CanSeeDocumentsAsync(ct))
        {
            return TypedResults.Forbid();
        }

        // The author is read from the authenticated request, never from the payload — a client that could name
        // the author could write a note in somebody else's name, and a note is append-only, so nothing could
        // correct it afterwards. It would also leave the forged note retractable only by the user it was
        // attributed to: RetractNoteCommandHandler compares the author against this same LocalUserId, and the
        // two agreeing is what makes that rule sound rather than merely conventional. Null here means the caller
        // has no mirrored local user yet; the validator turns that into a readable 400 rather than a note
        // written under nobody.
        var command = new CreateNoteCommand(
            req.Body, _currentUser.LocalUserId,
            req.PartnerId, req.CampaignId, req.ProjectId, req.ContactId, req.TaskId,
            req.IsIncident,
            // Absent stays absent: the nullability is the whole signal, so a request with no follow-up must not
            // arrive at the handler as an empty one.
            req.FollowUp is { } f
                ? new NoteFollowUpInput(f.Title, f.DueAt, f.TaskTypeId, f.AssigneeUserId, f.Priority)
                : null,
            // The note's only chance to carry tags: it is append-only, so there is no edit to add them later.
            req.TagIds,
            req.DocumentIds);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            // The location is the collection, not the resource: there is no GET /{id} to point at, and a
            // Location header naming a route that 404s would be worse than one naming the list the note is now
            // in. Filtering that list is how a client re-reads a single note.
            ResultStatus.Ok => TypedResults.Created(NoteApiRoutes.List, NoteMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }

    private async Task<bool> CanSeeDocumentsAsync(CancellationToken ct) =>
        await _permissions.HasPermissionAsync(SrmPermissions.Documents.Read, ct)
        || await _permissions.HasPermissionAsync(SrmPermissions.Documents.Manage, ct);
}
