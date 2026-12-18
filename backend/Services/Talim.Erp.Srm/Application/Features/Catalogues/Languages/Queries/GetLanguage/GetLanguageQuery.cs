using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Queries.GetLanguage;

public sealed record GetLanguageQuery(Guid Id) : IRequest<Result<LanguageDto>>;
