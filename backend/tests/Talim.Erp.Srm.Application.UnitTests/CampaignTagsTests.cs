using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.ChangeCampaignStatus;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.CreateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.UpdateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaigns;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Campaign tags through the shared tag core: existence and rule A (a retired tag may not be newly assigned, a
/// held one is kept) on both writes, the cap on every request naming tags, and every full response — read,
/// write and status change — naming them. The full reads load through <c>GetWithTagsAsync</c>: the root alone
/// would answer with no tags, and an edit would see every held tag as new.
/// </summary>
public class CampaignTagsTests
{
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid TypeId = Guid.NewGuid();

    private readonly Mock<ICampaignRepository> _repository = new();
    private readonly Mock<ICampaignTypeRepository> _types = new();
    private readonly Mock<IUserDirectory> _users = new();
    private readonly Mock<ICampaignCatalogueNameResolver> _names = new();
    private readonly Mock<ITagRepository> _tags = new();

    public CampaignTagsTests()
    {
        _types.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _names.Setup(n => n.ResolveAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CampaignCatalogueNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CampaignAggregate c, CancellationToken _) => c);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(t => ids.Contains(t.Id)).ToList());

    private CreateCampaignCommandHandler CreateHandler() =>
        new(_repository.Object, _types.Object, _users.Object, TimeProvider.System, _names.Object, _tags.Object);

    private UpdateCampaignCommandHandler UpdateHandler() =>
        new(_repository.Object, _types.Object, _users.Object, _names.Object, TimeProvider.System,
            new StubAggregateChangeProbe(), _tags.Object);

    private static CreateCampaignCommand Create(params Guid[] tagIds) =>
        new("Winter Appeal", TypeId, Start, End, TagIds: tagIds);

    private static UpdateCampaignCommand Update(Guid id, IReadOnlyList<Guid>? tagIds = null) =>
        new(id, "Winter Appeal", TypeId, Start, End, TagIds: tagIds);

    /// <summary>Seeded behind <c>GetWithTagsAsync</c> only — a handler still reaching for <c>GetByIdAsync</c>
    /// finds nothing.</summary>
    private CampaignAggregate Seeded(params Guid[] tagIds)
    {
        var campaign = CampaignAggregate.Create("Winter Appeal", Start, TypeId, CampaignPeriod.Create(Start, End));
        campaign.SetTags(tagIds);
        _repository.Setup(r => r.GetWithTagsAsync(campaign.Id, It.IsAny<CancellationToken>())).ReturnsAsync(campaign);
        return campaign;
    }

    // ── Create ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_WithKnownTags_CarriesThem()
    {
        var a = Tag.Create("Donor");
        KnownTags(a);

        var result = await CreateHandler().Handle(Create(a.Id, a.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([a.Id.ToString()], result.Value.Tags.Select(t => t.Id));
    }

    [Fact]
    public async Task Create_WithAnUnknownTag_ReturnsInvalidAndAddsNothing()
    {
        KnownTags();

        var result = await CreateHandler().Handle(Create(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("TagIds", error.Identifier);
        Assert.Equal(TagAssignment.UnknownTagsMessage, error.ErrorMessage);
        _repository.Verify(r => r.AddAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithARetiredTag_ReturnsInvalid()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);

        var result = await CreateHandler().Handle(Create(retired.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage == TagAssignment.RetiredTagsMessage);
    }

    [Fact]
    public async Task Create_NamingNoTags_LooksNothingUp()
    {
        var result = await CreateHandler().Handle(Create(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Update ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_KeepingAHeldRetiredTag_Succeeds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var campaign = Seeded(retired.Id);

        var result = await UpdateHandler().Handle(Update(campaign.Id, [retired.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], campaign.TagIds);
    }

    [Fact]
    public async Task Update_AddingARetiredTag_ReturnsInvalidAndLeavesTheCampaign()
    {
        var held = Tag.Create("Donor");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(held, retired);
        var campaign = Seeded(held.Id);

        var result = await UpdateHandler().Handle(
            Update(campaign.Id, [held.Id, retired.Id]) with { Name = "Renamed" }, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds");
        Assert.Equal([held.Id], campaign.TagIds);
        Assert.Equal("Winter Appeal", campaign.Name);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Full replace, the existing campaign-update contract: an omitted list clears its slice.</summary>
    [Fact]
    public async Task Update_OmittingTagIds_ClearsThem()
    {
        var campaign = Seeded(Guid.NewGuid());

        var result = await UpdateHandler().Handle(Update(campaign.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(campaign.TagIds);
    }

    // ── Full reads name the tags ─────────────────────────────────────────────

    private void NamesTags(params Tag[] tags) =>
        _names.Setup(n => n.ResolveAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CampaignCatalogueNames.From(tags.Select(t => (t.Id, t.Name))));

    [Fact]
    public async Task Get_LoadsTheTagsAndNamesThem()
    {
        var tag = Tag.Create("Donor");
        NamesTags(tag);
        var campaign = Seeded(tag.Id);

        var result = await new GetCampaignQueryHandler(_repository.Object, _names.Object)
            .Handle(new GetCampaignQuery(campaign.Id), CancellationToken.None);

        var named = Assert.Single(result.Value.Tags);
        Assert.Equal((tag.Id.ToString(), "Donor"), (named.Id, named.Name));
    }

    [Fact]
    public async Task ChangeStatus_AnswersWithTheTagsStillNamed()
    {
        var tag = Tag.Create("Donor");
        NamesTags(tag);
        var campaign = Seeded(tag.Id);

        var result = await new ChangeCampaignStatusCommandHandler(_repository.Object, _names.Object, TimeProvider.System)
            .Handle(new ChangeCampaignStatusCommand(campaign.Id, "Active"), CancellationToken.None);

        Assert.Equal([tag.Id.ToString()], result.Value.Tags.Select(t => t.Id));
    }

    [Fact]
    public void The_wire_response_carries_the_tags()
    {
        var tag = Tag.Create("Donor");
        var campaign = CampaignAggregate.Create("Winter Appeal", Start, TypeId, CampaignPeriod.Create(Start, End));
        campaign.SetTags([tag.Id]);

        var response = CampaignMappers.ToResponse(
            CampaignMappers.ToDto(campaign, CampaignCatalogueNames.From([(tag.Id, tag.Name)])));

        var item = Assert.Single(response.Tags);
        Assert.Equal((tag.Id.ToString(), "Donor"), (item.Id, item.Name));
    }

    // ── Resolver ─────────────────────────────────────────────────────────────

    private CampaignCatalogueNameResolver Resolver() =>
        new(_types.Object, new Mock<IUserDisplayNameDirectory>().Object, _tags.Object);

    [Fact]
    public async Task Resolver_NamesTheTags_RetiredOnesToo()
    {
        _types.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var campaign = CampaignAggregate.Create("Winter Appeal", Start, TypeId, CampaignPeriod.Create(Start, End));
        campaign.SetTags([retired.Id]);

        var names = await Resolver().ResolveAsync(campaign, CancellationToken.None);

        Assert.Equal("Legacy", names.NameFor(retired.Id));
    }

    [Fact]
    public async Task Resolver_WithNoTags_LooksNothingUp()
    {
        _types.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var campaign = CampaignAggregate.Create("Winter Appeal", Start, TypeId, CampaignPeriod.Create(Start, End));

        await Resolver().ResolveAsync(campaign, CancellationToken.None);

        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Cap ──────────────────────────────────────────────────────────────────

    private static List<Guid> Ids(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();

    [Fact]
    public void Every_request_naming_tags_rejects_more_than_the_cap()
    {
        var over = Ids(TagAssignment.MaxTagsPerRecord + 1);

        Assert.Contains(new CreateCampaignCommandValidator().Validate(Create([.. over])).Errors,
            e => e.PropertyName == "TagIds");
        Assert.Contains(new UpdateCampaignCommandValidator().Validate(Update(Guid.NewGuid(), over)).Errors,
            e => e.PropertyName == "TagIds");
        Assert.Contains(new ListCampaignsQueryValidator().Validate(new ListCampaignsQuery(TagIds: over)).Errors,
            e => e.PropertyName == "TagIds");
    }

    [Fact]
    public void The_cap_counts_distinct_tags()
    {
        var id = Guid.NewGuid();
        var repeated = Enumerable.Repeat(id, TagAssignment.MaxTagsPerRecord + 5).ToList();

        Assert.DoesNotContain(new UpdateCampaignCommandValidator().Validate(Update(Guid.NewGuid(), repeated)).Errors,
            e => e.PropertyName == "TagIds");
    }

    // ── List ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_HandsTheTagsToTheSpecification()
    {
        var tag = Guid.NewGuid();
        Ardalis.Specification.ISpecification<CampaignAggregate>? captured = null;
        _repository.Setup(r => r.ListAsync(It.IsAny<Ardalis.Specification.ISpecification<CampaignAggregate>>(), It.IsAny<CancellationToken>()))
            .Callback<Ardalis.Specification.ISpecification<CampaignAggregate>, CancellationToken>((s, _) => captured = s)
            .ReturnsAsync([]);
        _names.Setup(n => n.ResolveForListAsync(It.IsAny<IEnumerable<CampaignAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CampaignCatalogueNames.Empty);
        var tagged = CampaignAggregate.Create("Winter Appeal", Start, TypeId, CampaignPeriod.Create(Start, End));
        tagged.SetTags([tag]);
        var untagged = CampaignAggregate.Create("Spring Appeal", Start, TypeId, CampaignPeriod.Create(Start, End));

        await new ListCampaignsQueryHandler(_repository.Object, _names.Object)
            .Handle(new ListCampaignsQuery(TagIds: [tag]), CancellationToken.None);

        Assert.True(captured!.IsSatisfiedBy(tagged));
        Assert.False(captured.IsSatisfiedBy(untagged));
    }
}
