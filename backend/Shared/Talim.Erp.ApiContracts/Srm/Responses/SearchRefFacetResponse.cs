namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>A labelled facet bucket (a tag, a country, a responsible user): <c>id</c> is usable as the matching
/// filter value, <c>name</c> its label (the id when it cannot be resolved), <c>count</c> its hits.</summary>
public sealed record SearchRefFacetResponse(Guid Id, string Name, int Count);
