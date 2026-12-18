using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;

namespace Talim.Erp.Srm.Application.Features.Notes.Commands.RetractNote;

/// <summary>
/// Withdraws a note its author regrets. Three outcomes and nothing else: the note is not there (404), it is
/// somebody else's (403), or it goes (204).
/// <para>
/// <strong>403, not 404, for somebody else's note.</strong> Answering not-found would be hiding a note the
/// caller can already read in the list — the same permission covers both — so it buys no secrecy and costs a
/// caller the one message that would tell them what went wrong. <c>DeletePurchaseOrderNoteCommandHandler</c> in
/// the codebase this grew from records the same reasoning.
/// </para>
/// <para>
/// The load goes through <see cref="INoteRepository.GetVisibleByIdAsync"/> rather than the inherited key
/// lookup, which is what makes retracting an already-retracted note a deterministic 404 rather than whatever
/// EF's change tracker happens to hold. <c>DeleteAsync</c> then stages a <c>Remove()</c> that
/// <c>SoftDeleteInterceptor</c> turns into an update: the row survives, invisible.
/// </para>
/// </summary>
public sealed class RetractNoteCommandHandler(
    INoteRepository repository, ICurrentUserContext currentUser) : IRequestHandler<RetractNoteCommand, Result>
{
    public async ValueTask<Result> Handle(RetractNoteCommand request, CancellationToken ct)
    {
        var note = await repository.GetVisibleByIdAsync(request.Id, ct);
        if (note is null)
        {
            return Result.NotFound();
        }

        // An unresolved actor is nobody, and nobody is not the author. Comparing a null against the author id
        // rather than throwing keeps the answer a 403 — the caller is being refused, not erroring.
        if (currentUser.LocalUserId != note.AuthorUserId)
        {
            return Result.Forbidden();
        }

        await repository.DeleteAsync(note, ct);
        return Result.Success();
    }
}
