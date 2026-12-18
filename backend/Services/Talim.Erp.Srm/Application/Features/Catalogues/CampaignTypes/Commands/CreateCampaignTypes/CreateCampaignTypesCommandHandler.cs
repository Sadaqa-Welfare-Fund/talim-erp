using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.CreateCampaignTypes;

/// <summary>Bulk-creates campaign types: skip-existing by name, reject a code that collides with an existing
/// (different) type, all in one transaction.</summary>
public sealed class CreateCampaignTypesCommandHandler(ICampaignTypeRepository repository)
    : IRequestHandler<CreateCampaignTypesCommand, Result>
{
    private readonly ICampaignTypeRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateCampaignTypesCommand request, CancellationToken cancellationToken)
    {
        var distinct = request.Types
            .Where(t => !string.IsNullOrWhiteSpace(t.Name) && !string.IsNullOrWhiteSpace(t.Code))
            .GroupBy(t => t.Name.Trim().ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        if (distinct.Count == 0)
        {
            return Result.Success();
        }

        // In-request code collision.
        var dupCode = distinct.GroupBy(t => t.Code.Trim().ToUpperInvariant()).FirstOrDefault(g => g.Count() > 1);
        if (dupCode is not null)
        {
            return Result.Invalid(new ValidationError
            {
                Identifier = "Code",
                ErrorMessage = $"Code '{dupCode.Key}' is used by more than one campaign type in the request.",
            });
        }

        var existingByName = await _repository.ListAsync(
            new CampaignTypesByNamesSpecification(distinct.Select(t => t.Name)), cancellationToken);
        var existingNames = existingByName.Select(t => t.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinct.Where(t => !existingNames.Contains(t.Name.Trim().ToLowerInvariant())).ToList();
        if (toInsert.Count == 0)
        {
            return Result.Success();
        }

        // A code already owned by a (different) existing type is a conflict, not a skip.
        var codeOwners = await _repository.ListAsync(
            new CampaignTypesByCodesSpecification(toInsert.Select(t => t.Code)), cancellationToken);
        if (codeOwners.Count > 0)
        {
            return Result.Invalid(new ValidationError
            {
                Identifier = "Code",
                ErrorMessage = $"Code '{codeOwners[0].Code}' already belongs to another campaign type.",
            });
        }

        await _repository.AddRangeAsync(
            toInsert.Select(t => CampaignType.Create(t.Name, t.Code)).ToList(), cancellationToken);
        return Result.Success();
    }
}
