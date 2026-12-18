using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.CreateDocumentTypes;

/// <summary>One document type to create.</summary>
public sealed record CreateDocumentTypeInput(string Name, string? Description);

/// <summary>Bulk create: a list of document types, skip-existing + de-duplicated by name (idempotent).</summary>
public sealed record CreateDocumentTypesCommand(IReadOnlyList<CreateDocumentTypeInput> Items)
    : IRequest<Result>, ITransactional;
