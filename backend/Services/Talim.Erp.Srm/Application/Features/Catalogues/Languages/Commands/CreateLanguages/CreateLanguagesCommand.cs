using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Commands.CreateLanguages;

/// <summary>Bulk create: a list of language names, skip-existing + de-duplicated (idempotent).</summary>
public sealed record CreateLanguagesCommand(IReadOnlyList<string> Names)
    : IRequest<Result>, ITransactional;
