using Ardalis.Result;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerTags;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Events;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>The tags-only write behind the partner details card: replaces the tag set and nothing else — bank
/// accounts, countries and program areas never travel — under the same rule A and cap as the full update.</summary>
public class SetPartnerTagsTests
{
    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<ITagRepository> _tags = new();

    public SetPartnerTagsTests()
    {
        _repository.Setup(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(t => ids.Contains(t.Id)).ToList());

    private SetPartnerTagsCommandHandler Handler(params string[] modified) =>
        new(_repository.Object, _contacts.Object, PartnerTestData.NameResolver().Object, _tags.Object,
            TimeProvider.System, new StubAggregateChangeProbe(modified));

    private PartnerAggregate Seeded(params Guid[] tagIds)
    {
        var partner = PartnerTestData.ValidPartner("Acme Relief");
        partner.SetTags(tagIds);
        partner.ClearDomainEvents();
        _repository.Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(partner);
        return partner;
    }

    [Fact]
    public async Task Replaces_the_tag_set_and_persists()
    {
        var held = Tag.Create("Donor");
        var added = Tag.Create("Media");
        KnownTags(held, added);
        var record = Seeded(held.Id);

        var result = await Handler().Handle(new SetPartnerTagsCommand(record.Id, [held.Id, added.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { held.Id, added.Id }.Order(), record.TagIds.Order());
        _repository.Verify(r => r.UpdateAsync(record, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Leaves_every_other_field_untouched()
    {
        KnownTags();
        var record = Seeded();
        var before = (record.Name, string.Join(",", record.CountryIds), record.BankAccounts.Count, record.PartnerTypeId);

        var result = await Handler().Handle(new SetPartnerTagsCommand(record.Id, []), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(before, (record.Name, string.Join(",", record.CountryIds), record.BankAccounts.Count, record.PartnerTypeId));
    }

    [Fact]
    public async Task An_empty_list_clears_the_tags()
    {
        var record = Seeded(Guid.NewGuid());

        var result = await Handler().Handle(new SetPartnerTagsCommand(record.Id, []), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(record.TagIds);
    }

    [Fact]
    public async Task Unknown_record_is_not_found()
    {
        var result = await Handler().Handle(new SetPartnerTagsCommand(Guid.NewGuid(), []), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Keeping_a_held_retired_tag_succeeds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var record = Seeded(retired.Id);

        var result = await Handler().Handle(new SetPartnerTagsCommand(record.Id, [retired.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], record.TagIds);
    }

    [Fact]
    public async Task Adding_a_retired_tag_is_invalid_and_writes_nothing()
    {
        var held = Tag.Create("Donor");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(held, retired);
        var record = Seeded(held.Id);

        var result = await Handler().Handle(new SetPartnerTagsCommand(record.Id, [held.Id, retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds"
            && e.ErrorMessage == TagAssignment.RetiredTagsMessage);
        Assert.Equal([held.Id], record.TagIds);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_unknown_tag_is_invalid()
    {
        KnownTags();
        var record = Seeded();

        var result = await Handler().Handle(new SetPartnerTagsCommand(record.Id, [Guid.NewGuid()]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds"
            && e.ErrorMessage == TagAssignment.UnknownTagsMessage);
    }

    [Fact]
    public async Task A_change_is_recorded_in_the_activity_log()
    {
        var tag = Tag.Create("Donor");
        KnownTags(tag);
        var record = Seeded();

        await Handler("Tags").Handle(new SetPartnerTagsCommand(record.Id, [tag.Id]), CancellationToken.None);

        var updated = Assert.Single(record.DomainEvents.OfType<PartnerProfileUpdatedDomainEvent>());
        Assert.Equal(["Tags"], updated.ChangedFields);
    }

    // ── Validator ────────────────────────────────────────────────────────────

    [Fact]
    public void Validator_rejects_an_empty_id()
    {
        var errors = new SetPartnerTagsCommandValidator().Validate(new SetPartnerTagsCommand(Guid.Empty, [])).Errors;

        Assert.Contains(errors, e => e.PropertyName == "Id");
    }

    [Fact]
    public void Validator_rejects_more_than_the_cap()
    {
        var over = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord + 1).Select(_ => Guid.NewGuid()).ToList();

        var errors = new SetPartnerTagsCommandValidator().Validate(new SetPartnerTagsCommand(Guid.NewGuid(), over)).Errors;

        Assert.Contains(errors, e => e.PropertyName == "TagIds" && e.ErrorMessage == TagAssignment.TooManyTagsMessage);
    }

    [Fact]
    public void Validator_accepts_the_cap()
    {
        var at = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord).Select(_ => Guid.NewGuid()).ToList();

        Assert.Empty(new SetPartnerTagsCommandValidator().Validate(new SetPartnerTagsCommand(Guid.NewGuid(), at)).Errors);
    }
}
