using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.CreateCampaignTypes;

/// <summary>One campaign type to create — its name and 3-letter code.</summary>
public sealed record CampaignTypeInput(string Name, string Code);

/// <summary>Bulk create: skip-existing by name, de-duplicated; a code colliding with a different type is rejected.</summary>
public sealed record CreateCampaignTypesCommand(IReadOnlyList<CampaignTypeInput> Types)
    : IRequest<Result>, ITransactional;
