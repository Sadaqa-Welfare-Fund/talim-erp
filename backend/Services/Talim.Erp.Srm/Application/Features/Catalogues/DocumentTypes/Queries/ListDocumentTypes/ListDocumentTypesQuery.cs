using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Queries.ListDocumentTypes;

/// <summary>The catalogue list. <paramref name="ActiveOnly"/> is what lets an editor offer only current types
/// while a reader still resolves a retired one.</summary>
public sealed record ListDocumentTypesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<DocumentTypeDto>>>;
