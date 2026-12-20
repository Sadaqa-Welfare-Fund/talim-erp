using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Documents.Commands.DeleteDocument;

/// <summary>Removes a document: the row is marked deleted and its stored bytes are deleted once that commits.
/// The acting user is ambient — it comes from the request context, never the payload.</summary>
public sealed record DeleteDocumentCommand(Guid Id) : IRequest<Result>, ITransactional;
