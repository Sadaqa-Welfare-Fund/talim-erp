using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartners;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Partner tags through the shared tag core: the write path checks existence and rule A (a retired tag may not
/// be newly assigned, a held one is kept) the same way tasks do, the cap applies to every request naming tags,
/// and the full response names them.
/// </summary>
public class PartnerTagsTests
{
    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<ICountryRepository> _countries = new();
    private readonly Mock<ICityRepository> _cities = new();
    private readonly Mock<IProgramAreaRepository> _programAreas = new();
    private readonly Mock<IPartnerTypeRepository> _partnerTypes = new();
    private readonly Mock<IRedFlagRepository> _redFlags = new();
    private readonly Mock<ITagRepository> _tags = new();

    public PartnerTagsTests()
    {
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _partnerTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _repository.Setup(r => r.AddAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAggregate p, CancellationToken _) => p);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(known);

    private CreatePartnerCommandHandler CreateHandler() =>
        new(_repository.Object, _countries.Object, _cities.Object, _programAreas.Object, _partnerTypes.Object,
            _redFlags.Object, TimeProvider.System, PartnerTestData.NameResolver().Object, _tags.Object);

    private UpdatePartnerCommandHandler UpdateHandler() =>
        new(_repository.Object, _countries.Object, _cities.Object, _programAreas.Object, _partnerTypes.Object,
            new Mock<IContactRepository>().Object, PartnerTestData.NameResolver().Object,
            new StubAggregateChangeProbe([]), TimeProvider.System, _tags.Object);

    private PartnerAggregate Seeded(params Guid[] tagIds)
    {
        var partner = PartnerTestData.ValidPartner("Old Name");
        partner.SetTags(tagIds);
        _repository.Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(partner);
        return partner;
    }

    // ── Create ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_WithKnownTags_CarriesThem()
    {
        var tag = Tag.Create("Strategic");
        KnownTags(tag);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with { TagIds = [tag.Id, tag.Id] }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([tag.Id.ToString()], result.Value.Tags.Select(t => t.Id));
    }

    [Fact]
    public async Task Create_WithAnUnknownTag_ReturnsInvalidOnTagIds()
    {
        KnownTags();

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with { TagIds = [Guid.NewGuid()] }, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds"
            && e.ErrorMessage == TagAssignment.UnknownTagsMessage);
        _repository.Verify(r => r.AddAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithARetiredTag_ReturnsInvalid()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with { TagIds = [retired.Id] }, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage == TagAssignment.RetiredTagsMessage);
    }

    // ── Update ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_KeepingAHeldRetiredTag_Succeeds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var partner = Seeded(retired.Id);

        var result = await UpdateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id) with { TagIds = [retired.Id] }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], partner.TagIds);
    }

    [Fact]
    public async Task Update_AddingARetiredTag_ReturnsInvalidAndLeavesTheTags()
    {
        var held = Tag.Create("Strategic");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(held, retired);
        var partner = Seeded(held.Id);

        var result = await UpdateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id) with { TagIds = [held.Id, retired.Id] },
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal([held.Id], partner.TagIds);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Full replace, the existing partner-update contract: an omitted list clears its slice.</summary>
    [Fact]
    public async Task Update_OmittingTagIds_ClearsThem()
    {
        var partner = Seeded(Guid.NewGuid());

        var result = await UpdateHandler().Handle(PartnerTestData.ValidUpdateCommand(partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(partner.TagIds);
    }

    // ── Cap ──────────────────────────────────────────────────────────────────

    private static List<Guid> Ids(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();

    [Fact]
    public void Every_request_naming_tags_rejects_more_than_the_cap()
    {
        var over = Ids(TagAssignment.MaxTagsPerRecord + 1);

        Assert.Contains(new CreatePartnerCommandValidator()
            .Validate(PartnerTestData.ValidCreateCommand() with { TagIds = over }).Errors, e => e.PropertyName == "TagIds");
        Assert.Contains(new UpdatePartnerCommandValidator()
            .Validate(PartnerTestData.ValidUpdateCommand(Guid.NewGuid()) with { TagIds = over }).Errors,
            e => e.PropertyName == "TagIds");
        Assert.Contains(new ListPartnersQueryValidator()
            .Validate(new ListPartnersQuery(TagIds: over)).Errors, e => e.PropertyName == "TagIds");
    }

    [Fact]
    public void Every_request_naming_tags_accepts_the_cap()
    {
        var at = Ids(TagAssignment.MaxTagsPerRecord);

        Assert.DoesNotContain(new CreatePartnerCommandValidator()
            .Validate(PartnerTestData.ValidCreateCommand() with { TagIds = [.. at, at[0]] }).Errors,
            e => e.PropertyName == "TagIds");
        Assert.DoesNotContain(new UpdatePartnerCommandValidator()
            .Validate(PartnerTestData.ValidUpdateCommand(Guid.NewGuid()) with { TagIds = at }).Errors,
            e => e.PropertyName == "TagIds");
        Assert.DoesNotContain(new ListPartnersQueryValidator()
            .Validate(new ListPartnersQuery(TagIds: at)).Errors, e => e.PropertyName == "TagIds");
    }

    // ── Read side ────────────────────────────────────────────────────────────

    [Fact]
    public void The_full_response_names_the_tags()
    {
        var partner = PartnerTestData.ValidPartner();
        var tagId = Guid.NewGuid();
        partner.SetTags([tagId]);

        var dto = PartnerMappers.ToDto(partner, PartnerCatalogueNames.From([(tagId, "Strategic")]));

        Assert.Equal([(tagId.ToString(), "Strategic")], dto.Tags.Select(t => (t.Id, t.Name)));
    }

    [Fact]
    public async Task The_resolver_looks_the_tags_up_once()
    {
        var tag = Tag.Create("Strategic");
        var partner = PartnerTestData.ValidPartner();
        partner.SetTags([tag.Id]);
        KnownTags(tag);

        var names = await Resolver().ResolveAsync(partner, primaryContact: null, CancellationToken.None);

        Assert.Equal("Strategic", names.NameFor(tag.Id));
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private PartnerCatalogueNameResolver Resolver()
    {
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        var languages = new Mock<ILanguageRepository>();
        var programAreas = new Mock<IProgramAreaRepository>();
        var redFlags = new Mock<IRedFlagRepository>();
        var partnerTypes = new Mock<IPartnerTypeRepository>();
        countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        cities.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        languages.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        programAreas.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        redFlags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        partnerTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var contacts = new Mock<IContactRepository>();
        contacts.Setup(r => r.ListSpokenLanguageIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        return new PartnerCatalogueNameResolver(
            countries.Object, cities.Object, languages.Object, contacts.Object, programAreas.Object,
            redFlags.Object, partnerTypes.Object, new Mock<IUserDisplayNameDirectory>().Object, _tags.Object);
    }

    // ── List ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_HandsTheTagsToTheSpecification()
    {
        var tag = Guid.NewGuid();
        Ardalis.Specification.ISpecification<PartnerAggregate>? captured = null;
        _repository.Setup(r => r.ListAsync(It.IsAny<Ardalis.Specification.ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .Callback<Ardalis.Specification.ISpecification<PartnerAggregate>, CancellationToken>((s, _) => captured = s)
            .ReturnsAsync([]);
        var tagged = PartnerTestData.ValidPartner("Crescent Relief");
        tagged.SetTags([tag]);
        var untagged = PartnerTestData.ValidPartner("Hope Trust");

        await new ListPartnersQueryHandler(
                _repository.Object, PartnerTestData.NameResolver().Object, new Mock<IContactRepository>().Object)
            .Handle(new ListPartnersQuery(TagIds: [tag]), CancellationToken.None);

        Assert.True(captured!.IsSatisfiedBy(tagged));
        Assert.False(captured.IsSatisfiedBy(untagged));
    }
}
