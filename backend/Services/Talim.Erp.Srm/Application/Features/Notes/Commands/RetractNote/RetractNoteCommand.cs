using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Notes.Commands.RetractNote;

/// <summary>Retracts a note. The id is all it carries — the acting user comes from the request context, never
/// from a payload, so nobody can retract as somebody else by asking nicely. Non-generic <see cref="Result"/>:
/// the endpoint answers 204 and there is nothing to return.</summary>
public sealed record RetractNoteCommand(Guid Id) : IRequest<Result>, ITransactional;
