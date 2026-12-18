using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Queries.ListLanguages;

public sealed record ListLanguagesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<LanguageDto>>>;
