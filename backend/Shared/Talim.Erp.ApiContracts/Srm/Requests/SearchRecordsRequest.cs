using System.Text.Json.Serialization;

namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// Body for <c>POST /api/srm/search</c>. Every member is optional: no <c>q</c> (or one with no usable token) is
/// browse mode; no <c>types</c> means every readable type; <c>sort</c> is <c>relevance</c> | <c>updated</c>,
/// defaulting to relevance when <c>q</c> has tokens and to updated otherwise.
/// <para>
/// <c>filter</c> is the optional filter tree (<see cref="SearchFilterRequest"/>).
/// An unknown member is refused (400), never ignored: a member a newer client sends must not quietly return
/// unfiltered results. Local to the search contracts.
/// </para>
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SearchRecordsRequest(
    string? Q = null,
    IReadOnlyList<string>? Types = null,
    string? Sort = null,
    int PageNumber = 1,
    int PageSize = 20,
    SearchFilterRequest? Filter = null);
