using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartnerCompliance;

/// <summary>
/// Loads the partner, verifies the referenced catalogue ids exist, full-replaces its assessment and persists.
/// NotFound on unknown id; Invalid on the first unknown catalogue reference. The profile, the lifecycle status,
/// the approval and the MoU are untouched — only the assessment setters are called.
/// </summary>
public sealed class UpdatePartnerComplianceCommandHandler(
    IPartnerRepository repository,
    IProgramAreaRepository programAreaRepository,
    IRedFlagRepository redFlagRepository,
    IContactRepository contactRepository,
    TimeProvider timeProvider,
    IPartnerCatalogueNameResolver names,
    IAggregateChangeProbe changes,
    ICurrentUserContext currentUser)
    : IRequestHandler<UpdatePartnerComplianceCommand, Result<PartnerDto>>
{
    private readonly IPartnerRepository _repository = repository;
    private readonly IProgramAreaRepository _programAreaRepository = programAreaRepository;
    private readonly IRedFlagRepository _redFlagRepository = redFlagRepository;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly IAggregateChangeProbe _changes = changes;

    public async ValueTask<Result<PartnerDto>> Handle(
        UpdatePartnerComplianceCommand request, CancellationToken cancellationToken)
    {
        var partner = await _repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (partner is null)
        {
            return Result<PartnerDto>.NotFound();
        }

        var invalid = await ValidateCatalogueReferencesAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return Result<PartnerDto>.Invalid(invalid);
        }

        // Full replace: each setter takes the supplied value, so an omitted optional value clears its slice.
        partner.SetAssessment(request.RecommendationSummary, request.RedFlagIds);
        partner.SetProgramAreaJudgements(ToProgramAreaJudgements(request));
        partner.SetDueDiligenceStatus(
            SmartEnum<DueDiligenceStatus>.FromName(request.DueDiligenceStatus, ignoreCase: true),
            _timeProvider.GetUtcNow(),
            currentUser.LocalUserId);

        // After the setters, before the write is staged. RecordComplianceUpdated drops DueDiligenceStatus from
        // what it was handed: that field raises its own event and already has a row, so an edit that moved only
        // it must not produce a second line beside the first.
        partner.RecordComplianceUpdated(
            _timeProvider.GetUtcNow(), _changes.ModifiedPropertyNames(partner));

        await _repository.UpdateAsync(partner, cancellationToken);

        // A compliance update writes no contact, so the marker's database state is current.
        var primaryContact = await contactRepository.GetPrimaryForPartnerAsync(partner.Id, cancellationToken);
        var catalogueNames = await names.ResolveAsync(partner, primaryContact, cancellationToken);

        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, catalogueNames));
    }

    /// <summary>Verifies every referenced catalogue id exists, in the pinned order — program areas, then red
    /// flags — reporting only the first catalogue that fails. The profile's catalogues are not this request's
    /// concern. Absent or empty ids are skipped; requiring them is the validator's job.</summary>
    private async Task<ValidationError?> ValidateCatalogueReferencesAsync(
        UpdatePartnerComplianceCommand request, CancellationToken cancellationToken)
    {
        var judgedIds = NonEmpty(request.ProgramAreaJudgements?.Select(j => j.ProgramAreaId));
        if (!await _programAreaRepository.AllExistAsync(judgedIds, cancellationToken))
        {
            return Error(nameof(request.ProgramAreaJudgements), "One or more program-area ids do not exist.");
        }

        if (!await _redFlagRepository.AllExistAsync(NonEmpty(request.RedFlagIds), cancellationToken))
        {
            return Error(nameof(request.RedFlagIds), "One or more red flag ids do not exist.");
        }

        return null;
    }

    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).ToList();

    private static ValidationError Error(string identifier, string message) =>
        new() { Identifier = identifier, ErrorMessage = message };

    private static List<ProgramAreaAssignment>? ToProgramAreaJudgements(UpdatePartnerComplianceCommand request) =>
        request.ProgramAreaJudgements?
            .Select(pa => ProgramAreaAssignment.Create(pa.ProgramAreaId, PartnerMappers.ToProgramAreaRole(pa.Role)))
            .ToList();
}
