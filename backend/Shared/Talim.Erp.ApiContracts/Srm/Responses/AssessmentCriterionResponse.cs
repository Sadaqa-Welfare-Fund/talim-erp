namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// Wire shape of an assessment criterion catalogue record. Carries <see cref="PartnerTypeId"/> and
/// deliberately not the partner type's name: the administrative caller groups criteria by this id and is
/// already holding the partner types it renders the groups from, so denormalizing the name here would buy
/// nothing and cost the list handler a cross-aggregate lookup.
/// </summary>
public sealed record AssessmentCriterionResponse(
    Guid Id,
    Guid PartnerTypeId,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
