using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Commands.UpdateLanguage;

public sealed record UpdateLanguageCommand(Guid Id, string Name, bool IsActive)
    : IRequest<Result<LanguageDto>>, ITransactional;
