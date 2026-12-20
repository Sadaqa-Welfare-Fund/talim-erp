using System.Text.Json.Serialization;

namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// Every SRM module's statistics in one response — what the home dashboard renders in a single request instead of
/// seven.
/// <para>
/// It restates nothing. Each member is exactly the shape that module's own <c>/statistics</c> endpoint returns,
/// produced by the same query, so a metric added to a module appears here without this contract changing and the
/// two can never disagree about what a number means.
/// </para>
///
/// <para><b>A missing member is not a zero.</b> A member is absent — omitted from the JSON entirely, not present
/// as null — when the caller did not ask for that module, or when they lack its read permission. Rendering it as
/// "0 partners" is wrong in both cases: the first means "not requested", the second means "not yours to see", and
/// neither means "none exist". Clients must branch on presence, not coerce to a number.</para>
///
/// <para><b><paramref name="GeneratedAt"/> is the clock, not the data's age.</b> It is the instant this response
/// read its clock, and the instant every clock-dependent member was counted against — so
/// <c>projects.delayed</c> and <c>tasks.overdue</c> in one payload describe the same moment, and each is
/// reproducible from what was returned. The counts themselves come from successive queries with no common
/// snapshot, and are approximately-now in every dimension; this field says what the clock-dependent numbers
/// <em>mean</em>, not when the rows were true.</para>
/// </summary>
/// <param name="GeneratedAt">When the composite read its clock. Always present, even when no member uses it.</param>
/// <param name="Campaigns">Absent when not requested or not permitted.</param>
/// <param name="Partners">Absent when not requested or not permitted.</param>
/// <param name="Contacts">Absent when not requested or not permitted.</param>
/// <param name="Projects">Absent when not requested or not permitted. Its `delayed` used
/// <paramref name="GeneratedAt"/>.</param>
/// <param name="Tasks">Absent when not requested or not permitted. Its `overdue` used
/// <paramref name="GeneratedAt"/>.</param>
/// <param name="Notes">Absent when not requested or not permitted.</param>
/// <param name="Documents">Absent when not requested or not permitted.</param>
public sealed record SrmOverviewResponse(
    DateTimeOffset GeneratedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    CampaignStatisticsResponse? Campaigns = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    PartnerStatisticsResponse? Partners = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ContactStatisticsResponse? Contacts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    ProjectStatisticsResponse? Projects = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    TaskStatisticsResponse? Tasks = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    NoteStatisticsResponse? Notes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DocumentStatisticsResponse? Documents = null);
