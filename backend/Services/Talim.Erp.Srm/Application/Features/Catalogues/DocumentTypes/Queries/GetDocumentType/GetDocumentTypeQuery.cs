using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Queries.GetDocumentType;

public sealed record GetDocumentTypeQuery(Guid Id) : IRequest<Result<DocumentTypeDto>>;
