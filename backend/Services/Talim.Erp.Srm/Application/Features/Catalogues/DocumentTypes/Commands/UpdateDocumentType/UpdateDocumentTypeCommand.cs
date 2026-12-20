using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.UpdateDocumentType;

public sealed record UpdateDocumentTypeCommand(Guid Id, string Name, string? Description, bool IsActive)
    : IRequest<Result<DocumentTypeDto>>, ITransactional;
