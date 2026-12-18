using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Queries.ListCampaignTypes;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.ListAllCities;
using Talim.Erp.Srm.Application.Features.Catalogues.Countries.Queries.ListCountries;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Queries.ListDocumentTypes;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Queries.ListLanguages;
using Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Queries.ListPartnerTypes;
using Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Queries.ListProgramAreas;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Queries.ListProjectTypes;
using Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Queries.ListCurrencies;
using Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Queries.ListTaskTypes;
using Talim.Erp.Srm.Application.Features.Catalogues.Tags.Queries.ListTags;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Queries.ListRedFlags;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Infrastructure.Authorization;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues;

/// <summary>
/// Returns SRM catalogues as a map of key → [{ id, name }]. Country, City, Language, ProgramArea, PartnerType,
/// CampaignType, ProjectType, Currency, RedFlag, TaskType, Tag and DocumentType are read from their database tables (active
/// rows only), so their id is the row Guid;
/// the remaining catalogues — risk level, partner status, program-area role, due-diligence status, contact type,
/// contact channel, campaign status, project status, project priority, task status and task priority — are
/// projected from their SmartEnums, where the id is the code the commands accept. The frontend fetches this to
/// populate selects.
/// <para>
/// There is deliberately no <c>contactStatus</c>: a contact's activeness is a two-state boolean with no lookup
/// behind it (the contact two-axis change), so offering it here would invent a catalogue that does not exist.
/// </para>
/// <para>
/// There is deliberately no <c>assessmentCriterion</c> either, for the opposite reason: that catalogue is
/// real but does not fit here. Criteria are never picked from a dropdown — they are read against one partner
/// type on the assessment endpoints — so unlike <c>city</c> (a dependent catalogue that IS picked, and rides
/// here with a <c>parentId</c> for the client to group by), there is no select for this key to populate.
/// </para>
/// <para>
/// <c>?types=</c> narrows the response to the named catalogues — and, more to the point, narrows the work: an
/// unrequested catalogue is never queried. Omitting it returns everything, so an existing caller is unaffected.
/// The requested value is the response key, so nothing is translated in either direction.
/// </para>
/// <para>
/// This is the directory: `{ id, name }`, active rows, `srm.access`. It is not the catalogue admin surface —
/// `isActive`, the audit columns and the retired rows live on the per-catalogue endpoints, behind
/// `srm:catalogues.read`.
/// </para>
/// </summary>
public sealed class GetCataloguesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyDictionary<string, IReadOnlyList<CatalogueItemResponse>>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Catalogues");
        Summary(s => s.Summary =
            "Lists SRM catalogues as id + display name. ?types= selects which; omitting it returns all.");
    }

    public override async Task<Results<Ok<IReadOnlyDictionary<string, IReadOnlyList<CatalogueItemResponse>>>, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        var requested = Query<IEnumerable<string>>("types", isRequired: false)?.ToList();

        // Absent means everything — today's behaviour, so no existing caller breaks.
        var types = requested is null or { Count: 0 }
            ? Catalogues.Keys
            : requested;

        // An unknown type is rejected rather than skipped: a response quietly missing a key renders an empty
        // select and gives nobody a reason why.
        var unknown = types.Where(t => !Catalogues.ContainsKey(t)).ToList();
        if (unknown.Count > 0)
        {
            return TypedResults.Problem(
                detail: $"Unknown catalogue type(s): {string.Join(", ", unknown)}. "
                        + $"Valid types: {string.Join(", ", Catalogues.Keys)}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        // Fetch only what was asked for. Narrowing the response by discarding a fetched catalogue would look
        // identical from the outside and save nothing — the dispatch is the point.
        var response = new Dictionary<string, IReadOnlyList<CatalogueItemResponse>>();
        foreach (var type in types.Select(Canonical).Distinct(StringComparer.Ordinal))
        {
            response[type] = await Catalogues[type].Fetch(_mediator, ct);
        }

        return TypedResults.Ok<IReadOnlyDictionary<string, IReadOnlyList<CatalogueItemResponse>>>(response);
    }

    /// <summary>The canonical spelling of a type, whatever casing was asked for — a caller's casing must not
    /// reach the payload, because clients read the key.</summary>
    private static string Canonical(string type) =>
        Catalogues.Keys.First(k => k.Equals(type, StringComparison.OrdinalIgnoreCase));

    // ── What the directory can serve ──────────────────────────────────────────
    // One entry per catalogue, naming the response key and how to fetch it. A table rather than the dictionary
    // initialiser this used to be, because the keys have to be enumerable to be selected from.

    /// <summary>Fetches one catalogue. Async because the database-backed ones hit the database.</summary>
    private delegate ValueTask<IReadOnlyList<CatalogueItemResponse>> Fetch(IMediator mediator, CancellationToken ct);

    private sealed record Entry(Fetch Fetch);

    /// <summary>Keyed by the response key, which is also the accepted type name — ask for <c>country</c>, read
    /// <c>country</c>. Case-insensitive on the way in; the key here is the canonical spelling that goes out.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, Entry> Catalogues =
        new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase)
        {
            // Database-backed — id is the row Guid (as a string), name is the row name. These are the queries a
            // narrowed request skips, and the reason ?types= exists.
            ["country"] = new(async (m, ct) =>
                Project(await m.Send(new ListCountriesQuery(ActiveOnly: true), ct), c => (c.Id, c.Name, c.Code))),
            // The one dependent catalogue: each city carries its country as ParentId and the client groups,
            // which is what lets one flat opt-in fetch (?types=country,city) feed the country→city picker.
            // The country-scoped picker route stays for callers that prefer fetching one country on demand.
            ["city"] = new(async (m, ct) =>
                ProjectChildren(await m.Send(new ListAllCitiesQuery(ActiveOnly: true), ct), c => (c.Id, c.Name, c.CountryId))),
            ["language"] = new(async (m, ct) =>
                Project(await m.Send(new ListLanguagesQuery(ActiveOnly: true), ct), l => (l.Id, l.Name))),
            ["programArea"] = new(async (m, ct) =>
                Project(await m.Send(new ListProgramAreasQuery(ActiveOnly: true), ct), p => (p.Id, p.Name))),
            ["partnerType"] = new(async (m, ct) =>
                Project(await m.Send(new ListPartnerTypesQuery(ActiveOnly: true), ct), t => (t.Id, t.Name))),
            ["campaignType"] = new(async (m, ct) =>
                Project(await m.Send(new ListCampaignTypesQuery(ActiveOnly: true), ct), t => (t.Id, t.Name, t.Code))),
            ["redFlag"] = new(async (m, ct) =>
                Project(await m.Send(new ListRedFlagsQuery(ActiveOnly: true), ct), f => (f.Id, f.Name))),
            ["projectType"] = new(async (m, ct) =>
                Project(await m.Send(new ListProjectTypesQuery(ActiveOnly: true), ct), t => (t.Id, t.Name))),
            ["currency"] = new(async (m, ct) =>
                Project(await m.Send(new ListCurrenciesQuery(ActiveOnly: true), ct), c => (c.Id, c.Name, c.Code))),
            ["taskType"] = new(async (m, ct) =>
                Project(await m.Send(new ListTaskTypesQuery(ActiveOnly: true), ct), t => (t.Id, t.Name))),
            ["tag"] = new(async (m, ct) =>
                Project(await m.Send(new ListTagsQuery(ActiveOnly: true), ct), t => (t.Id, t.Name))),

            // A document cannot be uploaded without naming a type, so the type has to be selectable by whoever
            // uploads — and this directory is the surface an ordinary user can read. The per-catalogue endpoint
            // is behind srm:catalogues.read, which is administrative; leaving the type only there would make the
            // upload form unfillable for everybody who is not a catalogue admin.
            ["documentType"] = new(async (m, ct) =>
                Project(await m.Send(new ListDocumentTypesQuery(ActiveOnly: true), ct), t => (t.Id, t.Name))),

            // SmartEnums — id is the code the commands accept. Static: no query, either way.
            ["riskLevel"] = new((_, _) => ValueTask.FromResult(Project(RiskLevel.List))),
            ["partnerStatus"] = new((_, _) => ValueTask.FromResult(Project(PartnerStatus.List))),
            ["programAreaRole"] = new((_, _) => ValueTask.FromResult(Project(ProgramAreaRole.List))),
            ["dueDiligenceStatus"] = new((_, _) => ValueTask.FromResult(Project(DueDiligenceStatus.List))),

            // The contact catalogues are SmartEnums too, deliberately: a contact's type and preferred channel are
            // closed sets defined in code, unlike its country and language, which reference the database-backed
            // catalogues above. Activeness is a two-state boolean with no lookup, so it has no catalogue key.
            ["contactType"] = new((_, _) => ValueTask.FromResult(Project(ContactType.List))),
            ["contactChannel"] = new((_, _) => ValueTask.FromResult(Project(ContactChannel.List))),

            // Campaign status is a SmartEnum too — a code-defined lifecycle, unlike the campaign's type, which
            // points at the database-backed CampaignTypes catalogue above.
            ["campaignStatus"] = new((_, _) => ValueTask.FromResult(Project(CampaignStatus.List))),

            // Project status + priority are SmartEnums — a code-defined lifecycle and an ordered scale.
            ["projectStatus"] = new((_, _) => ValueTask.FromResult(Project(ProjectStatus.List))),
            ["projectPriority"] = new((_, _) => ValueTask.FromResult(Project(ProjectPriority.List))),

            // Task status + priority, for the same reason — and standing opposite the task's own type and
            // tags, which are database-backed catalogues an admin curates.
            ["taskStatus"] = new((_, _) => ValueTask.FromResult(Project(TaskItemStatus.List))),
            ["taskPriority"] = new((_, _) => ValueTask.FromResult(Project(TaskItemPriority.List))),
        };

    private static IReadOnlyList<CatalogueItemResponse> Project<T>(
        Ardalis.Result.Result<IReadOnlyCollection<T>> result, Func<T, (Guid Id, string Name)> select) =>
        result.Value.Select(x =>
        {
            var (id, name) = select(x);
            return new CatalogueItemResponse(id.ToString(), name);
        }).ToList();

    // Overload for the catalogues that carry a natural code (currency, country, campaign type). Code-less
    // catalogues keep the two-tuple overload above, so their Code stays null.
    private static IReadOnlyList<CatalogueItemResponse> Project<T>(
        Ardalis.Result.Result<IReadOnlyCollection<T>> result, Func<T, (Guid Id, string Name, string? Code)> select) =>
        result.Value.Select(x =>
        {
            var (id, name, code) = select(x);
            return new CatalogueItemResponse(id.ToString(), name, code);
        }).ToList();

    // For the dependent catalogues (city): the third value is the PARENT's Guid, projected as ParentId. A
    // distinct name rather than a Project overload because a (Guid, string, Guid) tuple would be one implicit
    // conversion away from the code overload above — the name states which slot the Guid fills.
    private static IReadOnlyList<CatalogueItemResponse> ProjectChildren<T>(
        Ardalis.Result.Result<IReadOnlyCollection<T>> result, Func<T, (Guid Id, string Name, Guid ParentId)> select) =>
        result.Value.Select(x =>
        {
            var (id, name, parentId) = select(x);
            return new CatalogueItemResponse(id.ToString(), name, Code: null, ParentId: parentId.ToString());
        }).ToList();

    private static IReadOnlyList<CatalogueItemResponse> Project<T>(IReadOnlyCollection<T> members)
        where T : ICatalogue =>
        members.Select(m => new CatalogueItemResponse(m.Id, m.DisplayName)).ToList();
}
