using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Commands.CreatePartnerTypes;

/// <summary>Bulk create: a list of partner-type names, skip-existing + de-duplicated (idempotent).</summary>
public sealed record CreatePartnerTypesCommand(IReadOnlyList<string> Names)
    : IRequest<Result>, ITransactional;
