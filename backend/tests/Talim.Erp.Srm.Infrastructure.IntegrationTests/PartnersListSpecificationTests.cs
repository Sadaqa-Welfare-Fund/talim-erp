using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the single-spec listing: one <see cref="PartnersListSpecification"/> drives both the page
/// (<c>ListAsync</c>) and the total (<c>CountAsync</c>). Ardalis <c>CountAsync</c> evaluates criteria-only,
/// so the count applies the filter and ignores the page window — the whole reason the separate
/// filter spec was removed.
/// <para>
/// The catalogue filters are exercised here rather than in a unit test because they are SQL: they translate to
/// EXISTS over the join tables, and an in-memory test would happily pass on a predicate EF cannot translate at
/// all.
/// </para>
/// </summary>
public sealed class PartnersListSpecificationTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    /// <summary>Named-optional wrapper over the spec's positional constructor — every test names only the
    /// filter it is about.</summary>
    private static PartnersListSpecification Spec(
        string? search = null,
        PartnerStatus? status = null,
        RiskLevel? riskLevel = null,
        bool? mouSigned = null,
        bool? approvedForNewProjects = null,
        IEnumerable<Guid>? countryIds = null,
        IEnumerable<Guid>? languageMatchedPartnerIds = null,
        IEnumerable<Guid>? servedProgramAreaIds = null,
        IEnumerable<Guid>? judgedProgramAreaIds = null,
        IEnumerable<Guid>? redFlagIds = null,
        IEnumerable<Guid>? partnerTypeIds = null,
        int pageNumber = 1,
        int pageSize = 20) =>
        new(search, status, riskLevel, mouSigned, approvedForNewProjects, countryIds, languageMatchedPartnerIds,
            servedProgramAreaIds, judgedProgramAreaIds, redFlagIds, partnerTypeIds, pageNumber, pageSize);

    private async Task<IReadOnlyList<string>> NamesAsync(PartnersListSpecification spec)
    {
        await using var context = CreateContext();
        var partners = await new PartnerRepository(context).ListAsync(spec, CancellationToken.None);
        return partners.Select(p => p.Name).OrderBy(n => n).ToList();
    }

    private async Task<int> CountAsync(PartnersListSpecification spec)
    {
        await using var context = CreateContext();
        return await new PartnerRepository(context).CountAsync(spec, CancellationToken.None);
    }

    [Fact]
    public async Task CountAsync_AppliesFilter_AndIgnoresPaging()
    {
        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var sydney = City.Create(au.Id, "Sydney");
            var ngo = PartnerType.Create("NGO");
            context.Countries.Add(au);
            context.Cities.Add(sydney);
            context.PartnerTypes.Add(ngo);
            for (var i = 1; i <= 5; i++)
            {
                context.Partners.Add(PartnerTestData.ValidPartner(au.Id, sydney.Id, ngo.Id, $"Acme {i}", Now));
            }

            context.Partners.Add(PartnerTestData.ValidPartner(au.Id, sydney.Id, ngo.Id, "Other One", Now));
            context.Partners.Add(PartnerTestData.ValidPartner(au.Id, sydney.Id, ngo.Id, "Other Two", Now));
            await context.SaveChangesAsync();
        }

        // Search in a different case than the seeded "Acme N" names — proves the case-insensitive filter.
        var spec = Spec(search: "acme", pageNumber: 1, pageSize: 2);

        await using (var context = CreateContext())
        {
            var repository = new PartnerRepository(context);
            var page = await repository.ListAsync(spec, CancellationToken.None);
            var total = await repository.CountAsync(spec, CancellationToken.None);

            Assert.Equal(2, page.Count);   // page window honoured
            Assert.Equal(5, total);        // case-insensitive filter ("acme"~"Acme"), full count — paging ignored, "Other" excluded
        }
    }

    [Fact]
    public async Task Filter_ByRiskLevel_AndMouSigned()
    {
        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var sydney = City.Create(au.Id, "Sydney");
            var ngo = PartnerType.Create("NGO");
            context.Countries.Add(au);
            context.Cities.Add(sydney);
            context.PartnerTypes.Add(ngo);
            var highSigned = PartnerTestData.ValidPartner(au.Id, sydney.Id, ngo.Id, "High Signed", Now);
            highSigned.SetPartnerType(ngo.Id);
            highSigned.SetAssessmentScore(2.00m, Now);
            highSigned.SignMou(Now, null);

            var lowUnsigned = PartnerTestData.ValidPartner(au.Id, sydney.Id, ngo.Id, "Low Unsigned", Now);
            lowUnsigned.SetPartnerType(ngo.Id);
            lowUnsigned.SetAssessmentScore(4.00m, Now);

            context.Partners.AddRange(highSigned, lowUnsigned);
            await context.SaveChangesAsync();
        }

        Assert.Equal(1, await CountAsync(Spec(riskLevel: RiskLevel.High)));
        Assert.Equal(1, await CountAsync(Spec(mouSigned: true)));
        Assert.Equal(1, await CountAsync(Spec(mouSigned: false)));
    }

    // ── Catalogue filters ─────────────────────────────────────────────────────

    private Guid _au, _ke, _en, _ar, _health, _edu, _ngo, _gov, _compliance, _financial;

    /// <summary>Seeds a fixed cast the catalogue-filter tests share:
    /// <code>
    /// Both       countries [AU, KE]  languages [EN, AR]  serves [Health, Edu]  flags [Compliance, Financial]  NGO
    /// AuOnly     countries [AU]      languages [EN]      judges  Health=AvoidFor                              Gov
    /// KeOnly     countries [KE]      languages [AR]      serves [Health]                                      Gov
    /// </code>
    /// The shape is what makes AND vs OR observable: "Both" is the only partner in AU *and* KE.</summary>
    private async Task SeedCastAsync()
    {
        await using var context = CreateContext();
        var au = Country.Create("Genovia", TestCatalogueCode.Next());
        var ke = Country.Create("Freedonia", TestCatalogueCode.Next());
        var sydney = City.Create(au.Id, "Sydney");
        var nairobi = City.Create(ke.Id, "Nairobi");
        var en = Language.Create("Elvish");
        var ar = Language.Create("Klingon");
        var health = ProgramArea.Create("Health");
        var edu = ProgramArea.Create("Education");
        var ngo = PartnerType.Create("NGO");
        var gov = PartnerType.Create("Government Agency");
        var compliance = RedFlag.Create("Compliance Issue");
        var financial = RedFlag.Create("Financial Irregularity");
        context.Countries.AddRange(au, ke);
        context.Cities.AddRange(sydney, nairobi);
        context.Languages.AddRange(en, ar);
        context.ProgramAreas.AddRange(health, edu);
        context.PartnerTypes.AddRange(ngo, gov);
        context.RedFlags.AddRange(compliance, financial);
        await context.SaveChangesAsync();

        (_au, _ke, _en, _ar, _health, _edu, _ngo, _gov, _compliance, _financial) =
            (au.Id, ke.Id, en.Id, ar.Id, health.Id, edu.Id, ngo.Id, gov.Id, compliance.Id, financial.Id);

        var both = PartnerTestData.ValidPartner(au.Id, sydney.Id, ngo.Id, "Both", Now);
        both.SetCountries([au.Id, ke.Id]);
        both.SetServedProgramAreas([health.Id, edu.Id]);
        both.SetAssessment(null, [compliance.Id, financial.Id]);

        var auOnly = PartnerTestData.ValidPartner(au.Id, sydney.Id, gov.Id, "AuOnly", Now);
        auOnly.SetCountries([au.Id]);
        auOnly.SetProgramAreaJudgements([ProgramAreaAssignment.Create(health.Id, ProgramAreaRole.AvoidFor)]);
        auOnly.SetAssessment(null, [compliance.Id]);

        var keOnly = PartnerTestData.ValidPartner(ke.Id, nairobi.Id, gov.Id, "KeOnly", Now);
        keOnly.SetCountries([ke.Id]);
        keOnly.SetServedProgramAreas([health.Id]);

        context.Partners.AddRange(both, auOnly, keOnly);
        await context.SaveChangesAsync();

        // Languages are no longer held by the partner — they are the union of what its linked, ACTIVE contacts
        // speak. "Both" gets its two languages from two different people, which is the case the filter's AND
        // has to satisfy across the partner's whole set rather than per contact.
        var bothEn = ContactTestData.ValidContact(au.Id, sydney.Id, "Both-EN");
        bothEn.SetLanguages([en.Id]);
        bothEn.LinkToPartner(both.Id, Now);

        var bothAr = ContactTestData.ValidContact(au.Id, sydney.Id, "Both-AR");
        bothAr.SetLanguages([ar.Id]);
        bothAr.LinkToPartner(both.Id, Now);

        var auEn = ContactTestData.ValidContact(au.Id, sydney.Id, "AuOnly-EN");
        auEn.SetLanguages([en.Id]);
        auEn.LinkToPartner(auOnly.Id, Now);

        var keAr = ContactTestData.ValidContact(ke.Id, nairobi.Id, "KeOnly-AR");
        keAr.SetLanguages([ar.Id]);
        keAr.LinkToPartner(keOnly.Id, Now);

        // Inactive, and the only speaker of Arabic for AuOnly — so it must NOT make AuOnly match Arabic.
        var auArInactive = ContactTestData.ValidContact(au.Id, sydney.Id, "AuOnly-AR-inactive", isActive: false);
        auArInactive.SetLanguages([ar.Id]);
        auArInactive.LinkToPartner(auOnly.Id, Now);

        context.Contacts.AddRange(bothEn, bothAr, auEn, keAr, auArInactive);
        await context.SaveChangesAsync();
    }

    /// <summary>Resolves the language filter the way the handler does — through the contacts side — so these
    /// cases exercise the real derivation rather than a hand-built id list.</summary>
    private async Task<IReadOnlyList<Guid>> PartnersSpeakingAsync(params Guid[] languageIds)
    {
        await using var context = CreateContext();
        return await new ContactRepository(context)
            .ListPartnerIdsSpeakingAllAsync(languageIds, CancellationToken.None);
    }

    [Fact]
    public async Task Filter_ByCountry()
    {
        await SeedCastAsync();

        Assert.Equal(["AuOnly", "Both"], await NamesAsync(Spec(countryIds: [_au])));
        Assert.Equal(["Both", "KeOnly"], await NamesAsync(Spec(countryIds: [_ke])));
    }

    [Fact]
    public async Task Filter_ByLanguage()
    {
        await SeedCastAsync();

        Assert.Equal(["AuOnly", "Both"], await NamesAsync(Spec(languageMatchedPartnerIds: await PartnersSpeakingAsync(_en))));
    }

    [Fact]
    public async Task Filter_ByRedFlag()
    {
        await SeedCastAsync();

        Assert.Equal(["AuOnly", "Both"], await NamesAsync(Spec(redFlagIds: [_compliance])));
        Assert.Equal(["Both"], await NamesAsync(Spec(redFlagIds: [_financial])));
    }

    /// <summary>Ids within one filter AND: two country ids ask for a partner in both, not either. The cast has
    /// a partner in each country alone precisely so an OR implementation would fail here.</summary>
    [Fact]
    public async Task Filter_IdsWithinAList_AreAnded()
    {
        await SeedCastAsync();

        Assert.Equal(["Both"], await NamesAsync(Spec(countryIds: [_au, _ke])));
        // Two languages, spoken by two DIFFERENT contacts of the same partner — the AND holds over the
        // partner's whole derived set. AuOnly's only Arabic speaker is inactive, so it does not qualify.
        Assert.Equal(["Both"], await NamesAsync(Spec(languageMatchedPartnerIds: await PartnersSpeakingAsync(_en, _ar))));
        Assert.Equal(["Both"], await NamesAsync(Spec(redFlagIds: [_compliance, _financial])));
    }

    [Fact]
    public async Task Filter_AddingAnId_Narrows()
    {
        await SeedCastAsync();

        var wide = await NamesAsync(Spec(countryIds: [_au]));
        var narrow = await NamesAsync(Spec(countryIds: [_au, _ke]));

        Assert.Subset(wide.ToHashSet(), narrow.ToHashSet());
        Assert.True(narrow.Count < wide.Count);
    }

    /// <summary>The one filter that ORs. A partner has exactly one type, so ANDing two type ids would match
    /// nothing — this test is what stops the asymmetry being "fixed" into a bug.</summary>
    [Fact]
    public async Task Filter_ByPartnerTypes_IsMembership_NotConjunction()
    {
        await SeedCastAsync();

        Assert.Equal(["Both"], await NamesAsync(Spec(partnerTypeIds: [_ngo])));
        Assert.Equal(["AuOnly", "Both", "KeOnly"], await NamesAsync(Spec(partnerTypeIds: [_ngo, _gov])));
    }

    /// <summary>Served and judged never match each other's rows: "Both" and "KeOnly" serve Health, "AuOnly"
    /// only carries a judgement for it.</summary>
    [Fact]
    public async Task Filter_ServedAndJudgedProgramAreas_AreDisjoint()
    {
        await SeedCastAsync();

        Assert.Equal(["Both", "KeOnly"], await NamesAsync(Spec(servedProgramAreaIds: [_health])));
        Assert.Equal(["AuOnly"], await NamesAsync(Spec(judgedProgramAreaIds: [_health])));
    }

    [Fact]
    public async Task Filter_ServedAndJudged_MatchTheSamePartner_WhenItCarriesBoth()
    {
        await SeedCastAsync();

        await using (var context = CreateContext())
        {
            var both = await context.Partners.Include(p => p.ProgramAreas).FirstAsync(p => p.Name == "Both");
            both.SetProgramAreaJudgements([ProgramAreaAssignment.Create(_health, ProgramAreaRole.RecommendedFor)]);
            await context.SaveChangesAsync();
        }

        Assert.Contains("Both", await NamesAsync(Spec(servedProgramAreaIds: [_health])));
        Assert.Contains("Both", await NamesAsync(Spec(judgedProgramAreaIds: [_health])));
    }

    [Fact]
    public async Task Filter_JudgedProgramArea_MatchesAnyJudgementRole()
    {
        await SeedCastAsync();

        // "AuOnly" is AvoidFor Health; the filter does not distinguish the role.
        Assert.Equal(["AuOnly"], await NamesAsync(Spec(judgedProgramAreaIds: [_health])));
    }

    [Fact]
    public async Task Filter_DifferentFilters_Compose()
    {
        await SeedCastAsync();

        Assert.Equal(["Both"], await NamesAsync(
            Spec(countryIds: [_ke], languageMatchedPartnerIds: await PartnersSpeakingAsync(_en))));
        Assert.Empty(await NamesAsync(Spec(countryIds: [_au], partnerTypeIds: [_ngo], redFlagIds: [_financial],
            search: "nothing-matches-this")));
    }

    [Fact]
    public async Task Filter_UnknownId_MatchesNothing()
    {
        await SeedCastAsync();

        Assert.Empty(await NamesAsync(Spec(countryIds: [Guid.NewGuid()])));
        Assert.Equal(0, await CountAsync(Spec(countryIds: [Guid.NewGuid()])));
    }

    [Fact]
    public async Task Filter_EmptyAndAbsent_DoNotRestrict()
    {
        await SeedCastAsync();

        var all = await NamesAsync(Spec());
        Assert.Equal(all, await NamesAsync(Spec(countryIds: [])));
        Assert.Equal(all, await NamesAsync(Spec(countryIds: [Guid.Empty])));
    }

    [Fact]
    public async Task Filter_TotalCount_ReflectsTheFilter_NotThePage()
    {
        await SeedCastAsync();

        var spec = Spec(countryIds: [_au], pageNumber: 1, pageSize: 1);

        await using var context = CreateContext();
        var repository = new PartnerRepository(context);
        var page = await repository.ListAsync(spec, CancellationToken.None);

        Assert.Single(page);                                              // page window
        Assert.Equal(2, await repository.CountAsync(spec, CancellationToken.None));  // AuOnly + Both
    }

    /// <summary>The property the whole "resolve the ids first, then filter inside the specification" shape
    /// exists to preserve: the total the caller is told and the rows it can actually walk describe the same
    /// query. Walking the pages one row at a time is what makes a filter the count cannot see observable —
    /// move the language predicate out of the specification and the total goes back to counting every partner
    /// while the pages keep returning the filtered few.</summary>
    [Fact]
    public async Task Filter_ByLanguage_TotalEqualsTheRowsWalkedAcrossPages()
    {
        await SeedCastAsync();

        var matched = await PartnersSpeakingAsync(_en);

        await using var context = CreateContext();
        var repository = new PartnerRepository(context);
        var total = await repository.CountAsync(
            Spec(languageMatchedPartnerIds: matched), CancellationToken.None);

        var walked = new List<string>();
        for (var pageNumber = 1; ; pageNumber++)
        {
            var page = await repository.ListAsync(
                Spec(languageMatchedPartnerIds: matched, pageNumber: pageNumber, pageSize: 1),
                CancellationToken.None);

            if (page.Count == 0)
            {
                break;
            }

            walked.AddRange(page.Select(p => p.Name));
        }

        Assert.Equal(2, total);
        Assert.Equal(total, walked.Count);
        Assert.Equal(["AuOnly", "Both"], walked.Order().ToList());
    }

    /// <summary>A supplied filter that matched nothing is not an absent filter. The two arrive as an empty list
    /// and a null, and collapsing them would hand back every partner for a language nobody speaks.</summary>
    [Fact]
    public async Task Filter_ByLanguage_NoMatch_IsNotTheSameAsNoFilter()
    {
        await SeedCastAsync();

        var unspoken = await PartnersSpeakingAsync(Guid.NewGuid());
        Assert.Empty(unspoken);

        Assert.Empty(await NamesAsync(Spec(languageMatchedPartnerIds: unspoken)));
        Assert.Equal(0, await CountAsync(Spec(languageMatchedPartnerIds: unspoken)));
        Assert.Equal(["AuOnly", "Both", "KeOnly"], await NamesAsync(Spec(languageMatchedPartnerIds: null)));
    }
}
