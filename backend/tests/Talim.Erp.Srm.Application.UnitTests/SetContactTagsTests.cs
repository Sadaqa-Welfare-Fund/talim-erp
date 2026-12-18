using Ardalis.Result;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactTags;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Events;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The tags-only write behind the details card: replaces the tag set and nothing else, under the same rule A
/// as the full update (a retired tag may not be newly assigned, a held one is kept) and the same cap.
/// </summary>
public class SetContactTagsTests
{
    private readonly Mock<IContactRepository> _repository = new();
    private readonly Mock<IContactCatalogueNameResolver> _names = new();
    private readonly Mock<ITagRepository> _tags = new();

    public SetContactTagsTests()
    {
        _names.Setup(n => n.ResolveAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ContactCatalogueNames.Empty);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(t => ids.Contains(t.Id)).ToList());

    private SetContactTagsCommandHandler Handler(params string[] modified) =>
        new(_repository.Object, _names.Object, _tags.Object, TimeProvider.System, new StubAggregateChangeProbe(modified));

    private ContactAggregate Seeded(params Guid[] tagIds)
    {
        var contact = ContactAggregate.Create(
            "Amina Yusuf", DateTimeOffset.UtcNow, EmailAddress.Create("amina@acme.org"), PhoneNumber.Create("+254700000000"));
        contact.SetTags(tagIds);
        contact.ClearDomainEvents();
        _repository.Setup(r => r.GetWithReferencesAsync(contact.Id, It.IsAny<CancellationToken>())).ReturnsAsync(contact);
        return contact;
    }

    [Fact]
    public async Task Replaces_the_tag_set_and_persists()
    {
        var held = Tag.Create("Donor");
        var added = Tag.Create("Media");
        KnownTags(held, added);
        var contact = Seeded(held.Id);

        var result = await Handler().Handle(new SetContactTagsCommand(contact.Id, [held.Id, added.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { held.Id, added.Id }.Order(), contact.TagIds.Order());
        _repository.Verify(r => r.UpdateAsync(contact, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Leaves_every_other_field_untouched()
    {
        var language = Guid.NewGuid();
        KnownTags();
        var contact = Seeded();
        contact.SetJobTitle("Field officer");
        contact.SetLanguages([language]);

        var result = await Handler().Handle(new SetContactTagsCommand(contact.Id, []), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Field officer", contact.JobTitle);
        Assert.Equal([language], contact.LanguageIds);
    }

    [Fact]
    public async Task An_empty_list_clears_the_tags()
    {
        var contact = Seeded(Guid.NewGuid());

        var result = await Handler().Handle(new SetContactTagsCommand(contact.Id, []), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(contact.TagIds);
    }

    [Fact]
    public async Task Unknown_contact_is_not_found()
    {
        var result = await Handler().Handle(new SetContactTagsCommand(Guid.NewGuid(), []), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Keeping_a_held_retired_tag_succeeds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var contact = Seeded(retired.Id);

        var result = await Handler().Handle(new SetContactTagsCommand(contact.Id, [retired.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], contact.TagIds);
    }

    [Fact]
    public async Task Adding_a_retired_tag_is_invalid_and_writes_nothing()
    {
        var held = Tag.Create("Donor");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(held, retired);
        var contact = Seeded(held.Id);

        var result = await Handler().Handle(new SetContactTagsCommand(contact.Id, [held.Id, retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds"
            && e.ErrorMessage == TagAssignment.RetiredTagsMessage);
        Assert.Equal([held.Id], contact.TagIds);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_unknown_tag_is_invalid()
    {
        KnownTags();
        var contact = Seeded();

        var result = await Handler().Handle(new SetContactTagsCommand(contact.Id, [Guid.NewGuid()]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds"
            && e.ErrorMessage == TagAssignment.UnknownTagsMessage);
    }

    [Fact]
    public async Task A_change_is_recorded_in_the_activity_log()
    {
        var tag = Tag.Create("Donor");
        KnownTags(tag);
        var contact = Seeded();

        await Handler("Tags").Handle(new SetContactTagsCommand(contact.Id, [tag.Id]), CancellationToken.None);

        var updated = Assert.Single(contact.DomainEvents.OfType<ContactUpdatedDomainEvent>());
        Assert.Equal(["Tags"], updated.ChangedFields);
    }

    [Fact]
    public async Task The_response_names_the_tags()
    {
        var tag = Tag.Create("Donor");
        KnownTags(tag);
        var contact = Seeded();
        _names.Setup(n => n.ResolveAsync(contact, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ContactCatalogueNames.From([(tag.Id, "Donor")]));

        var result = await Handler().Handle(new SetContactTagsCommand(contact.Id, [tag.Id]), CancellationToken.None);

        Assert.Equal([(tag.Id.ToString(), "Donor")], result.Value.Tags.Select(t => (t.Id, t.Name)));
    }

    // ── Validator ────────────────────────────────────────────────────────────

    [Fact]
    public void Validator_rejects_an_empty_id()
    {
        var errors = new SetContactTagsCommandValidator().Validate(new SetContactTagsCommand(Guid.Empty, [])).Errors;

        Assert.Contains(errors, e => e.PropertyName == "Id");
    }

    [Fact]
    public void Validator_rejects_more_than_the_cap()
    {
        var over = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord + 1).Select(_ => Guid.NewGuid()).ToList();

        var errors = new SetContactTagsCommandValidator().Validate(new SetContactTagsCommand(Guid.NewGuid(), over)).Errors;

        Assert.Contains(errors, e => e.PropertyName == "TagIds" && e.ErrorMessage == TagAssignment.TooManyTagsMessage);
    }

    [Fact]
    public void Validator_accepts_the_cap()
    {
        var at = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord).Select(_ => Guid.NewGuid()).ToList();

        var errors = new SetContactTagsCommandValidator().Validate(new SetContactTagsCommand(Guid.NewGuid(), at)).Errors;

        Assert.Empty(errors);
    }
}
