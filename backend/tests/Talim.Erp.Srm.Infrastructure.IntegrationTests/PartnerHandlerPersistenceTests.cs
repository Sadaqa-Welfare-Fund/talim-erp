using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerApproval;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartnerCompliance;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartner;
using Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartners;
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
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The layer that was missing, and whose absence let the catalogue links break unnoticed: a **real handler**
/// against a **real repository** against **real Postgres**.
/// <para>
/// The other two suites cannot see this class of bug. <c>UpdatePartnerCommandHandlerTests</c> mocks
/// <c>IPartnerRepository</c> — the mock hands back a fully-populated aggregate, so it cannot express "the
/// repository returned an unloaded collection", because the repository is what it replaced.
/// <c>PartnerUpdatePersistenceTests</c> loads the links by hand with <c>Include</c> and then calls the setters
/// directly — performing the exact step production omits, and never calling a handler. Both stayed green while
/// every partner read returned empty references and every PUT threw.
/// </para>
/// </summary>
public sealed class PartnerHandlerPersistenceTests : IAsyncLifetime
{
    /// <summary>This project has no mocking library — the point here is that nothing is mocked. Only the actor
    /// is stubbed, and only because the identity pipeline is not what is under test.</summary>
    private sealed class StubCurrentUser(Guid? localUserId) : ICurrentUserContext
    {
        public Guid? LocalUserId { get; private set; } = localUserId;

        public void Resolve(Guid? id) => LocalUserId = id;
    }

    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _partnerId, _au, _sydney, _ke, _en, _health, _ngo, _gov, _compliance;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await SeedAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    /// <summary>A partner holding one of each reference — the shape that makes "replace with what it already
    /// has" (the 500) and "replace with something new" (the silent append) both observable.</summary>
    private async Task SeedAsync()
    {
        await using var context = CreateContext();
        var au = Country.Create("Genovia", TestCatalogueCode.Next());
        var auCity = City.Create(au.Id, $"City-{Guid.NewGuid():N}");
        var ke = Country.Create("Freedonia", TestCatalogueCode.Next());
        var keCity = City.Create(ke.Id, $"City-{Guid.NewGuid():N}");
        var en = Language.Create("Elvish");
        var health = ProgramArea.Create("Health");
        var ngo = PartnerType.Create("NGO");
        var gov = PartnerType.Create("Government Agency");
        var compliance = RedFlag.Create("Compliance Issue");
        context.Countries.AddRange(au, ke);
        context.Cities.AddRange(auCity, keCity);
        context.Languages.Add(en);
        context.ProgramAreas.Add(health);
        context.PartnerTypes.AddRange(ngo, gov);
        context.RedFlags.Add(compliance);
        await context.SaveChangesAsync();
        (_au, _ke, _en, _health, _ngo, _gov, _compliance) =
            (au.Id, ke.Id, en.Id, health.Id, ngo.Id, gov.Id, compliance.Id);
        _sydney = await PartnerTestData.SeedCityAsync(context, au.Id, "Sydney");

        var partner = PartnerTestData.ValidPartner(au.Id, _sydney, ngo.Id, "Acme Relief", Now);
        partner.SetCountries([au.Id]);
        partner.SetServedProgramAreas([health.Id]);
        partner.SetAssessment("Watch the reporting", [compliance.Id]);
        partner.SetProgramAreaJudgements([ProgramAreaAssignment.Create(health.Id, ProgramAreaRole.AvoidFor)]);
        context.Partners.Add(partner);
        await context.SaveChangesAsync();
        _partnerId = partner.Id;

        // English is not one of the partner's own references any more — it arrives through a linked, ACTIVE
        // contact who speaks it, and the full-partner reads below resolve it from there
        // (`partner-spoken-languages`). Seeded as part of the fixture so those reads assert on a non-empty
        // derived set: an empty one would pass a weaker test than the one this suite exists to be.
        var contact = ContactTestData.ValidContact(au.Id, _sydney, "Amina Yusuf");
        contact.SetLanguages([en.Id]);
        contact.LinkToPartner(partner.Id, Now);
        context.Contacts.Add(contact);
        await context.SaveChangesAsync();
    }

    /// <summary>The real resolver, against the real catalogues — nothing stubbed. What a name resolves to is a
    /// database question, and this is the suite that asks the database.</summary>
    private static IPartnerCatalogueNameResolver Names(SrmDbContext c) =>
        new PartnerCatalogueNameResolver(
            new CountryRepository(c), new CityRepository(c), new LanguageRepository(c), new ContactRepository(c),
            new ProgramAreaRepository(c), new RedFlagRepository(c), new PartnerTypeRepository(c),
            new NoUserNames(), new TagRepository(c));

    private UpdatePartnerCommandHandler UpdateHandler(SrmDbContext c) =>
        new(new PartnerRepository(c), new CountryRepository(c), new CityRepository(c),
            new ProgramAreaRepository(c), new PartnerTypeRepository(c), new ContactRepository(c), Names(c),
            new AggregateChangeProbe(c), TimeProvider.System, new TagRepository(c));

    private UpdatePartnerComplianceCommandHandler ComplianceHandler(SrmDbContext c) =>
        new(new PartnerRepository(c), new ProgramAreaRepository(c), new RedFlagRepository(c),
            new ContactRepository(c), TimeProvider.System, Names(c), new AggregateChangeProbe(c),
            new StubCurrentUser(null));

    private UpdatePartnerCommand ValidUpdate(Guid partnerTypeId, IReadOnlyList<Guid>? countryIds = null) =>
        new(_partnerId, "Acme Global",
            PartnerTypeId: partnerTypeId,
            Email: "ops@acme.org",
            Phone: "+61400000001",
            AddressLine1: "1 George St",
            AddressCityId: _sydney,
            AddressState: "NSW",
            AddressPostalCode: "2000",
            AddressCountryId: _au,
            CountryIds: countryIds);

    /// <summary>`EfRepository.SaveChangesAsync` is a no-op — it only stages; `TransactionBehavior` owns the real
    /// save. A test that skips this asserts on nothing.</summary>
    private static Task SaveAsync(SrmDbContext context) => context.SaveChangesAsync();

    private async Task<List<Guid>> StoredCountriesAsync()
    {
        await using var context = CreateContext();
        return await context.Set<Domain.Partners.Aggregates.PartnerCountry>()
            .Where(pc => EF.Property<Guid>(pc, "PartnerId") == _partnerId)
            .Select(pc => pc.CountryId)
            .ToListAsync();
    }

    // ── Reads ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_ReturnsTheCatalogueReferences()
    {
        await using var context = CreateContext();

        var result = await new GetPartnerQueryHandler(
                new PartnerRepository(context), new ContactRepository(context), Names(context))
            .Handle(new GetPartnerQuery(_partnerId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // The ids are still there — they are what a write sends back — and now each carries its name.
        Assert.Equal([_au.ToString()], result.Value.Countries.Select(c => c.Id));
        Assert.Equal(["Genovia"], result.Value.Countries.Select(c => c.Name));
        Assert.Equal(["Elvish"], result.Value.Languages.Select(l => l.Name));
        Assert.Equal(["Health"], result.Value.ServedProgramAreas.Select(a => a.Name));
        Assert.Equal(["Compliance Issue"], result.Value.RedFlags.Select(f => f.Name));
        Assert.Equal("NGO", result.Value.PartnerType.Name);
        Assert.Equal("Genovia", result.Value.Address!.Country.Name);
        Assert.Single(result.Value.ProgramAreaJudgements,
            j => j.Id == _health.ToString() && j.Name == "Health" && j.Role == "AvoidFor");
    }

    /// <summary>The status/approval/mou handlers write only scalars, so their mutation was always sound — but
    /// they return a full PartnerDto, and ToDto projects the links. The response carried the same lie.</summary>
    [Fact]
    public async Task Approval_ResponseCarriesTheReferences()
    {
        await using var context = CreateContext();

        var result = await new SetPartnerApprovalCommandHandler(
                new PartnerRepository(context), new ContactRepository(context), TimeProvider.System,
                new StubCurrentUser(Guid.NewGuid()), Names(context))
            .Handle(new SetPartnerApprovalCommand(_partnerId, true, "Board approved"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.ApprovedForNewProjects);
        Assert.Equal(["Genovia"], result.Value.Countries.Select(c => c.Name));
        Assert.Equal(["Compliance Issue"], result.Value.RedFlags.Select(f => f.Name));
    }

    // ── Writes ────────────────────────────────────────────────────────────────

    /// <summary>The exact request that produced the 500 in production: replacing a reference set with one that
    /// overlaps what is already stored. EF saw a brand-new row and INSERTed over the existing one.</summary>
    [Fact]
    public async Task Update_WithAReferenceThePartnerAlreadyHas_Succeeds()
    {
        await using (var context = CreateContext())
        {
            var result = await UpdateHandler(context).Handle(ValidUpdate(_ngo, [_au]), CancellationToken.None);
            Assert.True(result.IsSuccess);
            await SaveAsync(context);   // 23505 duplicate key value violates "PK_PartnerCountries" before the fix
        }

        Assert.Equal([_au], await StoredCountriesAsync());
    }

    /// <summary>The dangerous one: no exception, `200`, and the old reference silently survives alongside the
    /// new one. Full-replace becomes append.</summary>
    [Fact]
    public async Task Update_WithADisjointSet_Replaces_DoesNotAppend()
    {
        await using (var context = CreateContext())
        {
            var result = await UpdateHandler(context).Handle(ValidUpdate(_gov, [_ke]), CancellationToken.None);
            Assert.True(result.IsSuccess);
            await SaveAsync(context);
        }

        Assert.Equal([_ke], await StoredCountriesAsync());   // [_au, _ke] before the fix
    }

    /// <summary>
    /// The edit and the row it leaves commit together. The handler stages the partner write and registers the
    /// event; the event handler stages the log row; one save commits both — which is what
    /// <c>TransactionBehavior</c> does in production, the repositories only staging.
    /// <para>
    /// This is also where the wiring is proved end to end: the field names in the description came from the
    /// real change probe reading the real change tracker, not from a stub.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Update_CommitsTheEditAndItsActivityRowTogether()
    {
        await using (var context = CreateContext())
        {
            var partner = await new PartnerRepository(context).GetWithReferencesAsync(_partnerId, default);

            var result = await UpdateHandler(context).Handle(ValidUpdate(_ngo, [_au]), CancellationToken.None);
            Assert.True(result.IsSuccess);

            var recorded = Assert.Single(
                partner!.DomainEvents.OfType<Domain.Partners.Events.PartnerProfileUpdatedDomainEvent>());

            await new Application.Features.Partners.Events.PartnerProfileUpdatedDomainEventHandler(
                    new PartnerActivityLogRepository(context))
                .Handle(recorded, CancellationToken.None);

            await SaveAsync(context);
        }

        await using (var context = CreateContext())
        {
            var row = Assert.Single(
                await context.PartnerActivityLogs
                    .Where(l => l.PartnerId == _partnerId && l.Action == "ProfileUpdated")
                    .ToListAsync());

            // "Acme Relief" -> "Acme Global", and the e-mail and phone the command replaces. Names, never
            // values: the stored address and number appear nowhere in the row.
            Assert.StartsWith("Partner profile updated (", row.Description, StringComparison.Ordinal);
            Assert.Contains("Name", row.Description, StringComparison.Ordinal);
            Assert.DoesNotContain("Acme Global", row.Description, StringComparison.Ordinal);
            Assert.DoesNotContain("ops@acme.org", row.Description, StringComparison.Ordinal);
            Assert.DoesNotContain("+61400000001", row.Description, StringComparison.Ordinal);

            Assert.Equal("Acme Global", (await context.Partners.SingleAsync(p => p.Id == _partnerId)).Name);
        }
    }

    [Fact]
    public async Task Update_WithNoReferences_Clears()
    {
        await using (var context = CreateContext())
        {
            var result = await UpdateHandler(context).Handle(ValidUpdate(_ngo), CancellationToken.None);
            Assert.True(result.IsSuccess);
            await SaveAsync(context);
        }

        Assert.Empty(await StoredCountriesAsync());
    }

    [Fact]
    public async Task Compliance_WithARedFlagThePartnerAlreadyHas_Succeeds()
    {
        await using (var context = CreateContext())
        {
            var result = await ComplianceHandler(context).Handle(
                new UpdatePartnerComplianceCommand(_partnerId, "Approved", RedFlagIds: [_compliance]),
                CancellationToken.None);
            Assert.True(result.IsSuccess);
            await SaveAsync(context);
        }

        await using var final = CreateContext();
        var partner = await final.Partners.Include(p => p.RedFlags).FirstAsync(p => p.Id == _partnerId);
        Assert.Equal([_compliance], partner.RedFlagIds);
    }

    [Fact]
    public async Task Compliance_JudgementsReplace_DoNotAppend()
    {
        await using (var context = CreateContext())
        {
            var result = await ComplianceHandler(context).Handle(
                new UpdatePartnerComplianceCommand(
                    _partnerId, "Approved",
                    ProgramAreaJudgements: [new UpdatePartnerComplianceProgramAreaInput(_health, "RecommendedFor")]),
                CancellationToken.None);
            Assert.True(result.IsSuccess);
            await SaveAsync(context);
        }

        await using var final = CreateContext();
        var partner = await final.Partners.Include(p => p.ProgramAreas).FirstAsync(p => p.Id == _partnerId);

        // Count the whole set, not "is there a RecommendedFor". The seeded AvoidFor must be GONE — asserting
        // with a predicate would find the new row and never notice the old one surviving the replace.
        var judgement = Assert.Single(partner.ProgramAreaJudgements);
        Assert.Equal(ProgramAreaRole.RecommendedFor, judgement.Role);
        Assert.Equal([_health], partner.ServedProgramAreaIds);   // the claim is the profile's; compliance leaves it
    }

    /// <summary>
    /// The round-trip `docs/API.md` prescribes: read, send the ids back unchanged, expect no change.
    /// <para>
    /// Before the fix this test **passed by accident** — the read returned `[]`, the write cleared nothing, and
    /// the original row survived. Two bugs cancelling out. The assert on the read is what makes it prove the
    /// path instead of the coincidence.
    /// </para>
    /// </summary>
    [Fact]
    public async Task ReadRoundTrippedIntoAWrite_IsLossless()
    {
        Guid[] countryIds;

        await using (var context = CreateContext())
        {
            var read = await new GetPartnerQueryHandler(
                    new PartnerRepository(context), new ContactRepository(context), Names(context))
                .Handle(new GetPartnerQuery(_partnerId), CancellationToken.None);
            // Exactly what a client does: take the id out of the { id, name } it was given, and send it back.
            countryIds = [.. read.Value.Countries.Select(c => Guid.Parse(c.Id))];
        }

        // If the read hands back nothing, the write below is a no-op and the assertion at the end passes for
        // the wrong reason.
        Assert.Equal([_au], countryIds);

        await using (var context = CreateContext())
        {
            var result = await UpdateHandler(context).Handle(ValidUpdate(_ngo, countryIds), CancellationToken.None);
            Assert.Equal(ResultStatus.Ok, result.Status);
            await SaveAsync(context);
        }

        Assert.Equal([_au], await StoredCountriesAsync());
    }
}
