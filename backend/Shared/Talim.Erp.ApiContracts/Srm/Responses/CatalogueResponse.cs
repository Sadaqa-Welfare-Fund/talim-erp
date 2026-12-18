namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>One catalogue entry — a stable <paramref name="Id"/> (Guid string for DB catalogues, code for
/// SmartEnum catalogues), its display <paramref name="Name"/>, an optional natural <paramref name="Code"/>
/// (ISO/short code) for the catalogues that carry one (currency, country, campaign type), and an optional
/// <paramref name="ParentId"/> for the dependent catalogues whose rows belong to another catalogue's row
/// (city → country) — the client groups by it to drive a dependent picker; null for the rest.</summary>
public sealed record CatalogueItemResponse(string Id, string Name, string? Code = null, string? ParentId = null);
