using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.CreateAssessmentCriteria;

/// <summary>
/// Bulk-creates assessment criteria under one partner type with skip-existing de-duplication, in a single
/// transaction. "Does this partner type exist?" is a PartnerTypes rule, so it is asked through that
/// aggregate's own repository rather than reimplemented here.
/// </summary>
public sealed class CreateAssessmentCriteriaCommandHandler(
    IAssessmentCriterionRepository repository,
    IPartnerTypeRepository partnerTypeRepository)
    : IRequestHandler<CreateAssessmentCriteriaCommand, Result>
{
    private readonly IAssessmentCriterionRepository _repository = repository;
    private readonly IPartnerTypeRepository _partnerTypeRepository = partnerTypeRepository;

    public async ValueTask<Result> Handle(CreateAssessmentCriteriaCommand request, CancellationToken cancellationToken)
    {
        // Stateful, so it belongs here rather than in the validator. Invalid rather than NotFound: the partner
        // type is an input to a create, not the resource being addressed, and the caller fixes it by sending a
        // different id.
        if (!await _partnerTypeRepository.ExistsAsync(request.PartnerTypeId, cancellationToken))
        {
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.PartnerTypeId),
                ErrorMessage = $"Partner type '{request.PartnerTypeId}' does not exist.",
            });
        }

        var distinctNames = request.Names
            .Select(n => n.Trim())
            .Where(n => n.Length > 0)
            .GroupBy(n => n.ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        if (distinctNames.Count == 0)
        {
            return Result.Success();
        }

        // Scoped to this partner type: a name already taken under a different type is not a collision.
        var existing = await _repository.ListAsync(
            new AssessmentCriteriaByNamesSpecification(request.PartnerTypeId, distinctNames), cancellationToken);
        var existingNames = existing.Select(c => c.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctNames
            .Where(n => !existingNames.Contains(n.ToLowerInvariant()))
            .Select(n => AssessmentCriterion.Create(request.PartnerTypeId, n))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
