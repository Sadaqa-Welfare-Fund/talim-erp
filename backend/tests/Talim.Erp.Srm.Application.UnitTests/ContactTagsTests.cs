using Ardalis.Result;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContacts;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Contact tags through the shared tag core: existence and rule A (a retired tag may not be newly assigned, a
/// held one is kept) on both writes, the cap on every request naming tags, and the full response naming them.
/// Create is a batch, so its errors are keyed by entry — and the tag lookup is one query for the whole batch,
/// checked per entry in memory and reused to name the tags in the response.
/// </summary>
public class ContactTagsTests
{
    private readonly Mock<IContactRepository> _repository = new();
    private readonly Mock<ICountryRepository> _countries = new();
    private readonly Mock<ICityRepository> _cities = new();
    private readonly Mock<ILanguageRepository> _languages = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<IContactCatalogueNameResolver> _names = new();
    private readonly Mock<ITagRepository> _tags = new();

    public ContactTagsTests()
    {
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _languages.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _languages.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _names.Setup(n => n.ResolveForListAsync(It.IsAny<IEnumerable<ContactAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ContactCatalogueNames.Empty);
        _names.Setup(n => n.ResolveAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ContactCatalogueNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ContactAggregate c, CancellationToken _) => c);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    /// <summary>The repository answers with whichever of <paramref name="known"/> were asked for, as the real
    /// one does — so a per-entry fallback lookup sees only its own entry's tags.</summary>
    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(t => ids.Contains(t.Id)).ToList());

    private CreateContactCommandHandler CreateHandler() =>
        new(_repository.Object, _countries.Object, _cities.Object, _languages.Object, _partners.Object,
            TimeProvider.System, _names.Object, _tags.Object);

    private UpdateContactCommandHandler UpdateHandler() =>
        new(_repository.Object, _countries.Object, _cities.Object, _languages.Object, _partners.Object,
            _names.Object, TimeProvider.System, new StubAggregateChangeProbe([]), _tags.Object);

    private static CreateContactItem Item(params Guid[] tagIds) => new(
        "Amina Yusuf", Email: "amina@acme.org", Phone: "+254700000000", TagIds: tagIds);

    private static UpdateContactCommand Update(Guid id, IReadOnlyList<Guid>? tagIds = null) => new(
        id, "Amina Yusuf", Email: "amina@acme.org", Phone: "+254700000000", TagIds: tagIds);

    private ContactAggregate Seeded(params Guid[] tagIds)
    {
        var contact = ContactAggregate.Create(
            "Amina Yusuf", DateTimeOffset.UtcNow, EmailAddress.Create("amina@acme.org"), PhoneNumber.Create("+254700000000"));
        contact.SetTags(tagIds);
        _repository.Setup(r => r.GetWithReferencesAsync(contact.Id, It.IsAny<CancellationToken>())).ReturnsAsync(contact);
        return contact;
    }

    // ── Create ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_WithKnownTags_CarriesThemAndLooksThemUpOnce()
    {
        var a = Tag.Create("Donor");
        var b = Tag.Create("Media");
        KnownTags(a, b);

        var result = await CreateHandler().Handle(
            new CreateContactCommand([Item(a.Id, a.Id), Item(b.Id)]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([a.Id.ToString()], result.Value[0].Tags.Select(t => t.Id));
        Assert.Equal([b.Id.ToString()], result.Value[1].Tags.Select(t => t.Id));
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_WithAnUnknownTag_NamesTheEntryThatCarriesIt()
    {
        var known = Tag.Create("Donor");
        KnownTags(known);

        var result = await CreateHandler().Handle(
            new CreateContactCommand([Item(known.Id), Item(Guid.NewGuid())]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("Contacts[1].TagIds", error.Identifier);
        Assert.Equal(TagAssignment.UnknownTagsMessage, error.ErrorMessage);
        _repository.Verify(r => r.AddAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithARetiredTag_ReturnsInvalid()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);

        var result = await CreateHandler().Handle(new CreateContactCommand([Item(retired.Id)]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Contacts[0].TagIds"
            && e.ErrorMessage == TagAssignment.RetiredTagsMessage);
    }

    [Fact]
    public async Task Create_NamingNoTags_LooksNothingUp()
    {
        var result = await CreateHandler().Handle(new CreateContactCommand([Item()]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Update ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_KeepingAHeldRetiredTag_Succeeds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var contact = Seeded(retired.Id);

        var result = await UpdateHandler().Handle(Update(contact.Id, [retired.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], contact.TagIds);
    }

    [Fact]
    public async Task Update_AddingARetiredTag_ReturnsInvalidAndLeavesTheTags()
    {
        var held = Tag.Create("Donor");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(held, retired);
        var contact = Seeded(held.Id);

        var result = await UpdateHandler().Handle(Update(contact.Id, [held.Id, retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds");
        Assert.Equal([held.Id], contact.TagIds);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Full replace, the existing contact-update contract: an omitted list clears its slice.</summary>
    [Fact]
    public async Task Update_OmittingTagIds_ClearsThem()
    {
        var contact = Seeded(Guid.NewGuid());

        var result = await UpdateHandler().Handle(Update(contact.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(contact.TagIds);
    }

    // ── Cap ──────────────────────────────────────────────────────────────────

    private static List<Guid> Ids(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();

    [Fact]
    public void Every_request_naming_tags_rejects_more_than_the_cap()
    {
        var over = Ids(TagAssignment.MaxTagsPerRecord + 1);

        Assert.Contains(new CreateContactCommandValidator()
            .Validate(new CreateContactCommand([Item([.. over])])).Errors, e => e.PropertyName == "Contacts[0].TagIds");
        Assert.Contains(new UpdateContactCommandValidator()
            .Validate(Update(Guid.NewGuid(), over)).Errors, e => e.PropertyName == "TagIds");
        Assert.Contains(new ListContactsQueryValidator()
            .Validate(new ListContactsQuery(TagIds: over)).Errors, e => e.PropertyName == "TagIds");
    }

    [Fact]
    public void Every_request_naming_tags_accepts_the_cap()
    {
        var at = Ids(TagAssignment.MaxTagsPerRecord);

        Assert.DoesNotContain(new CreateContactCommandValidator()
            .Validate(new CreateContactCommand([Item([.. at, at[0]])])).Errors, e => e.PropertyName.EndsWith("TagIds"));
        Assert.DoesNotContain(new UpdateContactCommandValidator()
            .Validate(Update(Guid.NewGuid(), at)).Errors, e => e.PropertyName == "TagIds");
        Assert.DoesNotContain(new ListContactsQueryValidator()
            .Validate(new ListContactsQuery(TagIds: at)).Errors, e => e.PropertyName == "TagIds");
    }

    // ── Read side ────────────────────────────────────────────────────────────

    [Fact]
    public void The_full_response_names_the_tags()
    {
        var contact = Seeded();
        var tagId = Guid.NewGuid();
        contact.SetTags([tagId]);

        var dto = ContactMappers.ToDto(contact, ContactCatalogueNames.From([(tagId, "Donor")]));

        Assert.Equal([(tagId.ToString(), "Donor")], dto.Tags.Select(t => (t.Id, t.Name)));
    }

    [Fact]
    public async Task The_resolver_names_the_tags_with_one_lookup()
    {
        var tag = Tag.Create("Donor");
        var contact = Seeded(tag.Id);
        KnownTags(tag);
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        cities.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var names = await new ContactCatalogueNameResolver(
                countries.Object, cities.Object, _languages.Object, _partners.Object, _tags.Object)
            .ResolveAsync(contact, CancellationToken.None);

        Assert.Equal("Donor", names.NameFor(tag.Id));
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── List ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_HandsTheTagsToTheSpecification()
    {
        var tag = Guid.NewGuid();
        Ardalis.Specification.ISpecification<ContactAggregate>? captured = null;
        _repository.Setup(r => r.ListAsync(It.IsAny<Ardalis.Specification.ISpecification<ContactAggregate>>(), It.IsAny<CancellationToken>()))
            .Callback<Ardalis.Specification.ISpecification<ContactAggregate>, CancellationToken>((s, _) => captured = s)
            .ReturnsAsync([]);
        var tagged = ContactAggregate.Create(
            "Amina Yusuf", DateTimeOffset.UtcNow, EmailAddress.Create("amina@acme.org"), PhoneNumber.Create("+254700000000"));
        tagged.SetTags([tag]);
        var untagged = ContactAggregate.Create(
            "Omar Said", DateTimeOffset.UtcNow, EmailAddress.Create("omar@acme.org"), PhoneNumber.Create("+254700000001"));

        await new ListContactsQueryHandler(_repository.Object, _names.Object)
            .Handle(new ListContactsQuery(TagIds: [tag]), CancellationToken.None);

        Assert.True(captured!.IsSatisfiedBy(tagged));
        Assert.False(captured.IsSatisfiedBy(untagged));
    }
}
