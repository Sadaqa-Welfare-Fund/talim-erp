namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>One assessment criterion to create. The partner type is not on the item — it comes from the
/// route, so a criterion without one is unrepresentable.</summary>
public sealed record CreateAssessmentCriterionItem(string Name);

/// <summary>Bulk create payload — a top-level JSON array of criteria for the partner type named in the route.
/// Names already present under that partner type and in-payload duplicates are skipped server-side.</summary>
public sealed class CreateAssessmentCriteriaRequest : List<CreateAssessmentCriterionItem>;

/// <summary>Full-replace of a criterion's editable fields. The partner type is absent by design: a criterion
/// cannot be moved to another type.</summary>
public sealed record UpdateAssessmentCriterionRequest(string Name, bool IsActive);
