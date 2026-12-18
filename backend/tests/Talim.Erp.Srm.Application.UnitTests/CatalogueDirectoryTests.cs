using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Catalogues;
using Talim.Erp.Srm.Application.DTOs;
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

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The directory's `?types=` selection, driven through the real endpoint so the query-string binding runs for
/// real.
/// <para>
/// The load-bearing test here is <see cref="RequestingOneCatalogue_DoesNotQueryTheOthers"/>: it asserts on the
/// **dispatch**, not the response. Every other test in this file would pass on a fetch-everything-then-filter
/// implementation — identical payload, five queries, zero saved. Only the un-sent query tells them apart.
/// </para>
/// </summary>
public class CatalogueDirectoryTests
{
    private static readonly Guid SeededCountryId = Guid.NewGuid();

    private readonly Mock<IMediator> _mediator = new();

    public CatalogueDirectoryTests()
    {
        Returns<ListCountriesQuery, CountryDto>(new CountryDto(Guid.NewGuid(), "Australia", "AUS", true, default, null, null, null));
        Returns<ListAllCitiesQuery, CityDto>(new CityDto(Guid.NewGuid(), SeededCountryId, "Adelaide", true, default, null, null, null));
        Returns<ListLanguagesQuery, LanguageDto>(new LanguageDto(Guid.NewGuid(), "English", true, default, null, null, null));
        Returns<ListProgramAreasQuery, ProgramAreaDto>(new ProgramAreaDto(Guid.NewGuid(), "Health", null, true, default, null, null, null));
        Returns<ListPartnerTypesQuery, PartnerTypeDto>(new PartnerTypeDto(Guid.NewGuid(), "NGO", true, default, null, null, null));
        Returns<ListCampaignTypesQuery, CampaignTypeDto>(new CampaignTypeDto(Guid.NewGuid(), "Fundraising", "FUN", true, default, null, null, null));
        Returns<ListRedFlagsQuery, RedFlagDto>(new RedFlagDto(Guid.NewGuid(), "Compliance Issue", true, default, null, null, null));
        Returns<ListProjectTypesQuery, ProjectTypeDto>(new ProjectTypeDto(Guid.NewGuid(), "Emergency Response", true, default, null, null, null));
        Returns<ListCurrenciesQuery, CurrencyDto>(new CurrencyDto(Guid.NewGuid(), "USD", "US Dollar", true, default, null, null, null));
        Returns<ListTaskTypesQuery, TaskTypeDto>(new TaskTypeDto(Guid.NewGuid(), "Call", true, default, null, null, null));
        Returns<ListTagsQuery, TagDto>(new TagDto(Guid.NewGuid(), "Follow-up", true, default, null, null, null));
        Returns<ListDocumentTypesQuery, DocumentTypeDto>(new DocumentTypeDto(Guid.NewGuid(), "MoU", "The signed agreement.", true, default, null, null, null));
    }

    private void Returns<TQuery, TDto>(TDto item)
        where TQuery : IRequest<Result<IReadOnlyCollection<TDto>>> =>
        _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<IReadOnlyCollection<TDto>>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<IReadOnlyCollection<TDto>>.Success([item])));

    /// <summary>Drives the endpoint against a query string and returns the map it produced, or null on a
    /// non-200.</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<CatalogueItemResponse>>?> GetAsync(string queryString)
    {
        var ep = Factory.Create<GetCataloguesEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString),
            _mediator.Object);

        var result = await ep.ExecuteAsync(CancellationToken.None);
        return result.Result is Ok<IReadOnlyDictionary<string, IReadOnlyList<CatalogueItemResponse>>> ok
            ? ok.Value
            : null;
    }

    private void VerifyQueried<TDto>(Times times) =>
        _mediator.Verify(
            m => m.Send(It.IsAny<IRequest<Result<IReadOnlyCollection<TDto>>>>(), It.IsAny<CancellationToken>()),
            times);

    // ── The compatibility guarantee ───────────────────────────────────────────

    /// <summary>No `types` means everything — today's behaviour. This is what keeps the current frontend
    /// working, so it gets its own test.</summary>
    [Fact]
    public async Task NoTypes_ReturnsEveryCatalogue()
    {
        var all = await GetAsync("");

        Assert.NotNull(all);
        Assert.Equal(
            ["country", "city", "language", "programArea", "partnerType", "campaignType", "redFlag", "projectType",
             "currency", "taskType", "tag", "documentType", "riskLevel", "partnerStatus", "programAreaRole",
             "dueDiligenceStatus", "contactType", "contactChannel", "campaignStatus", "projectStatus",
             "projectPriority", "taskStatus", "taskPriority"],
            all.Keys);
    }

    // ── Selecting ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task OneType_ReturnsOnlyThatKey()
    {
        var all = await GetAsync("?types=country");

        Assert.NotNull(all);
        Assert.Equal(["country"], all.Keys);
        Assert.Equal(["Australia"], all["country"].Select(i => i.Name));
    }

    [Fact]
    public async Task CommaSeparatedAndRepeatedKeys_BindTheSame()
    {
        var comma = await GetAsync("?types=country,riskLevel");
        var repeated = await GetAsync("?types=country&types=riskLevel");

        Assert.Equal(["country", "riskLevel"], comma!.Keys);
        Assert.Equal(comma.Keys, repeated!.Keys);
    }

    /// <summary>One DB-backed catalogue and one free SmartEnum in the same request.</summary>
    [Fact]
    public async Task MixingADatabaseTypeAndASmartEnum_ReturnsBoth()
    {
        var all = await GetAsync("?types=country,riskLevel");

        Assert.Equal(["Australia"], all!["country"].Select(i => i.Name));
        Assert.Contains(all["riskLevel"], i => i.Id == "High");
    }

    // ── The point of the change ───────────────────────────────────────────────

    /// <summary>
    /// **The one test that matters.** Narrowing the response is the means; not doing the work is the point. A
    /// "fetch everything, filter the dictionary" implementation returns exactly the same payload and passes
    /// every other test in this file.
    /// </summary>
    [Fact]
    public async Task RequestingOneCatalogue_DoesNotQueryTheOthers()
    {
        await GetAsync("?types=country");

        VerifyQueried<CountryDto>(Times.Once());
        VerifyQueried<LanguageDto>(Times.Never());
        VerifyQueried<ProgramAreaDto>(Times.Never());
        VerifyQueried<PartnerTypeDto>(Times.Never());
        VerifyQueried<RedFlagDto>(Times.Never());
    }

    /// <summary>The SmartEnum catalogues are static — asking for one should touch the database not at
    /// all.</summary>
    [Fact]
    public async Task RequestingOnlySmartEnums_QueriesNothing()
    {
        var all = await GetAsync("?types=riskLevel,partnerStatus");

        Assert.Equal(["riskLevel", "partnerStatus"], all!.Keys);
        VerifyQueried<CountryDto>(Times.Never());
        VerifyQueried<LanguageDto>(Times.Never());
        VerifyQueried<ProgramAreaDto>(Times.Never());
        VerifyQueried<PartnerTypeDto>(Times.Never());
        VerifyQueried<RedFlagDto>(Times.Never());
    }

    /// <summary>The contact catalogues are SmartEnums too, deliberately: a contact's type, status and channel
    /// are closed sets defined in code, so they cost no query — unlike its country and language, which
    /// reference the database-backed catalogues.</summary>
    [Fact]
    public async Task RequestingContactCatalogues_QueriesNothing()
    {
        var all = await GetAsync("?types=contactType,contactChannel");

        Assert.Equal(["contactType", "contactChannel"], all!.Keys);
        VerifyQueried<CountryDto>(Times.Never());
        VerifyQueried<LanguageDto>(Times.Never());
        VerifyQueried<ProgramAreaDto>(Times.Never());
        VerifyQueried<PartnerTypeDto>(Times.Never());
        VerifyQueried<RedFlagDto>(Times.Never());
    }

    /// <summary>Each contact catalogue carries its SmartEnum code as the id and its display label as the name —
    /// the code being what the commands accept back.</summary>
    [Fact]
    public async Task ContactCatalogues_CarryTheCodeAsId()
    {
        var all = await GetAsync("?types=contactChannel");

        var channels = all!["contactChannel"];
        Assert.Contains(channels, c => c.Id == "WhatsApp" && c.Name == "WhatsApp");
        Assert.Contains(channels, c => c.Id == "Email");
        Assert.Contains(channels, c => c.Id == "Phone");
    }

    [Fact]
    public async Task NoTypes_QueriesEveryDatabaseCatalogueExactlyOnce()
    {
        await GetAsync("");

        VerifyQueried<CountryDto>(Times.Once());
        VerifyQueried<LanguageDto>(Times.Once());
        VerifyQueried<ProgramAreaDto>(Times.Once());
        VerifyQueried<PartnerTypeDto>(Times.Once());
        VerifyQueried<CampaignTypeDto>(Times.Once());
        VerifyQueried<RedFlagDto>(Times.Once());
    }

    // ── Rejecting ─────────────────────────────────────────────────────────────

    /// <summary>An unknown type is a `400`, not a silent skip: a response quietly missing a key renders an empty
    /// select and gives nobody a reason why.</summary>
    [Fact]
    public async Task UnknownType_IsRejected_AndNamesTheOffender()
    {
        var ep = Factory.Create<GetCataloguesEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString("?types=nonsense"),
            _mediator.Object);

        var result = await ep.ExecuteAsync(CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Contains("nonsense", problem.ProblemDetails.Detail);
    }

    [Fact]
    public async Task UnknownType_QueriesNothing()
    {
        await GetAsync("?types=country,nonsense");

        // Rejected before any work — no partial response, no wasted query.
        VerifyQueried<CountryDto>(Times.Never());
    }

    // ── Spelling ──────────────────────────────────────────────────────────────

    /// <summary>The caller's casing resolves but never reaches the payload — the key keeps its canonical
    /// spelling, because clients read it.</summary>
    [Fact]
    public async Task TypeMatchingIsCaseInsensitive_ButTheKeyIsCanonical()
    {
        var all = await GetAsync("?types=COUNTRY,ProgramArea");

        Assert.Equal(["country", "programArea"], all!.Keys);
    }

    /// <summary>An absent key means "not asked for"; an empty list means "no items". Two different facts, and
    /// the response keeps them apart.</summary>
    [Fact]
    public async Task AnUnrequestedCatalogue_IsAbsent_NotEmpty()
    {
        var all = await GetAsync("?types=country");

        Assert.False(all!.ContainsKey("language"));
    }

    // ── The task catalogues ───────────────────────────────────────────────────

    /// <summary>Task type and tag are database-backed, so their items carry the row Guid as the id — unlike a
    /// task's status and priority, which arrive as SmartEnums in a later change.</summary>
    [Fact]
    public async Task TaskCatalogues_AreOfferedFromTheDatabase()
    {
        var all = await GetAsync("?types=taskType,tag");

        Assert.Equal(["taskType", "tag"], all!.Keys);
        Assert.Equal(["Call"], all["taskType"].Select(i => i.Name));
        Assert.Equal(["Follow-up"], all["tag"].Select(i => i.Name));
        Assert.All(all["taskType"], i => Assert.True(Guid.TryParse(i.Id, out _)));
        Assert.All(all["tag"], i => Assert.True(Guid.TryParse(i.Id, out _)));
    }

    // ── The document catalogue ────────────────────────────────────────────────

    /// <summary>
    /// Document type has to be here, not only on its own admin endpoint. This directory is `srm.access`, which
    /// every SRM user holds; the per-catalogue endpoint is `srm:catalogues.read`, which is administrative. A type
    /// reachable only through the second is one an ordinary uploader cannot populate a select from — and a
    /// document cannot be uploaded without naming a type, so the upload form would be unfillable for them.
    /// </summary>
    [Fact]
    public async Task DocumentType_IsOfferedFromTheDatabase()
    {
        var all = await GetAsync("?types=documentType");

        Assert.Equal(["documentType"], all!.Keys);
        Assert.Equal(["MoU"], all["documentType"].Select(i => i.Name));
        Assert.All(all["documentType"], i => Assert.True(Guid.TryParse(i.Id, out _)));
    }

    /// <summary>Active rows only — the query the directory sends says so, and offering a retired type would
    /// invite somebody to file a new document against it.</summary>
    [Fact]
    public async Task DocumentType_IsRequestedActiveOnly()
    {
        await GetAsync("?types=documentType");

        _mediator.Verify(
            m => m.Send(
                It.Is<ListDocumentTypesQuery>(q => q.ActiveOnly == true),
                It.IsAny<CancellationToken>()),
            Times.Once());
    }

    /// <summary>The dispatch, not the payload: a request that does not name it must not read the table.</summary>
    [Fact]
    public async Task NotRequestingDocumentType_DoesNotQueryTheTable()
    {
        await GetAsync("?types=country");

        VerifyQueried<DocumentTypeDto>(Times.Never());
    }

    /// <summary>The dispatch, not the payload: a request naming neither task catalogue must not read either
    /// table.</summary>
    [Fact]
    public async Task RequestingNeitherTaskCatalogue_QueriesNeitherTable()
    {
        await GetAsync("?types=country");

        VerifyQueried<TaskTypeDto>(Times.Never());
        VerifyQueried<TagDto>(Times.Never());
    }

    [Fact]
    public async Task NoTypes_QueriesTheTaskCataloguesExactlyOnce()
    {
        await GetAsync("");

        VerifyQueried<TaskTypeDto>(Times.Once());
        VerifyQueried<TagDto>(Times.Once());
    }

    /// <summary>A task's status and priority are SmartEnums — a code-defined lifecycle and an ordered scale —
    /// standing opposite the task's own type and tags, which are database-backed. So they carry their code as
    /// the id and cost no query, however they are requested.</summary>
    [Fact]
    public async Task TaskStatusAndPriority_AreServedFromCode_WithTheCodeAsId()
    {
        var all = await GetAsync("?types=taskStatus,taskPriority");

        Assert.Equal(["taskStatus", "taskPriority"], all!.Keys);
        Assert.Contains(all["taskStatus"], i => i.Id == "Pending");
        Assert.Contains(all["taskStatus"], i => i.Id == "InProgress" && i.Name == "In Progress");
        Assert.Contains(all["taskPriority"], i => i.Id == "Urgent");

        // Blocked is not a status — it is the orthogonal impediment axis, so it must never appear here.
        Assert.DoesNotContain(all["taskStatus"], i => i.Id == "Blocked");

        VerifyQueried<TaskTypeDto>(Times.Never());
        VerifyQueried<TagDto>(Times.Never());
        VerifyQueried<CountryDto>(Times.Never());
    }

    // ── The dependent catalogue ───────────────────────────────────────────────

    /// <summary>The one key whose items carry a parent: each city names its country as `parentId`, which is
    /// what lets a single `?types=country,city` fetch feed the country→city dependent picker — the client
    /// groups by it, no second request on country change.</summary>
    [Fact]
    public async Task City_IsOffered_WithItsCountryAsParentId()
    {
        var all = await GetAsync("?types=country,city");

        Assert.Equal(["country", "city"], all!.Keys);
        var city = Assert.Single(all["city"]);
        Assert.Equal("Adelaide", city.Name);
        Assert.Equal(SeededCountryId.ToString(), city.ParentId);
        Assert.True(Guid.TryParse(city.Id, out _));
        Assert.Null(city.Code);
    }

    /// <summary>Every non-dependent catalogue keeps a null ParentId — the field is the dependent catalogues'
    /// alone, exactly as Code belongs to the coded ones.</summary>
    [Fact]
    public async Task FlatCatalogues_CarryNoParentId()
    {
        var all = await GetAsync("?types=country,riskLevel");

        Assert.All(all!["country"], i => Assert.Null(i.ParentId));
        Assert.All(all["riskLevel"], i => Assert.Null(i.ParentId));
    }

    /// <summary>Active rows only, like every database-backed key here — a retired city must not be offered to
    /// a picker.</summary>
    [Fact]
    public async Task City_IsRequestedActiveOnly()
    {
        await GetAsync("?types=city");

        _mediator.Verify(
            m => m.Send(
                It.Is<ListAllCitiesQuery>(q => q.ActiveOnly == true),
                It.IsAny<CancellationToken>()),
            Times.Once());
    }

    /// <summary>The dispatch, not the payload: cities scale with countries, so a form that does not ask for
    /// them must not pay the query.</summary>
    [Fact]
    public async Task NotRequestingCity_DoesNotQueryTheTable()
    {
        await GetAsync("?types=country");

        VerifyQueried<CityDto>(Times.Never());
    }
}
