using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.Features.Partners.Mappers;

/// <summary>
/// What a partner's references resolve to: looked up by the query handler, handed to the mapper. Exists so the
/// mapper stays a pure projection — it is given what it needs, it never reaches for a repository.
/// </summary>
/// <remarks>
/// The name is now narrower than the contents: it also carries the resolved primary contact, which is not a
/// catalogue. Renaming the type and its interface would touch the constructor of every handler that returns a
/// partner, so the inaccuracy is left here and named rather than paid for — worth revisiting if a third
/// non-catalogue reference joins it.
/// </remarks>
/// <remarks>
/// Takes bare (id, name) pairs rather than the catalogue aggregates: the five roots share no interface (their
/// ids are <c>Guid</c>s from <c>AuditableEntity</c>, while <c>ICatalogue</c> describes the SmartEnums' string
/// codes), and a mapper helper takes primitives anyway.
/// <para>
/// Built from one lookup per catalogue, never one per reference, and never filtered by <c>IsActive</c> — a
/// partner referencing a retired row still reads back with that row's name.
/// </para>
/// </remarks>
public sealed class PartnerCatalogueNames
{
    private readonly Dictionary<Guid, string> _names;

    private PartnerCatalogueNames(
        Dictionary<Guid, string> names,
        ContactAggregate? primaryContact = null,
        IReadOnlyCollection<Guid>? spokenLanguageIds = null)
    {
        _names = names;
        PrimaryContact = primaryContact;
        SpokenLanguageIds = spokenLanguageIds ?? [];
    }

    public static PartnerCatalogueNames Empty { get; } = new([]);

    /// <summary>
    /// The partner's primary contact, loaded when it has one. Null both when the partner has no primary and —
    /// in principle — when the id points at nothing: <c>Partner.PrimaryContactId</c> is the one reference with
    /// no foreign key, deliberately, so the database does not guarantee the row. Nothing deletes a contact
    /// today, so the second case is unreachable; if it ever occurs the partner reads back with a null contact
    /// rather than failing the query.
    /// </summary>
    public ContactAggregate? PrimaryContact { get; }

    /// <summary>
    /// The partner's languages, as ids — the distinct union of what its linked, active contacts speak.
    /// <para>
    /// Carried here rather than read off the partner because the partner does not hold them: they are derived,
    /// not stored (`partner-spoken-languages`). This type already carries more than a name map — the whole
    /// primary-contact aggregate rides along for the same reason — so it is the seam every full-partner read
    /// already goes through, and the one place this can arrive without seven handlers each asking.
    /// </para>
    /// <para>
    /// Empty means no active contact speaks anything, which is a real answer rather than a failure to resolve.
    /// </para>
    /// </summary>
    public IReadOnlyCollection<Guid> SpokenLanguageIds { get; }

    /// <summary>Returns these names carrying the resolved primary contact. Separate from <see cref="From"/>
    /// because the contact is not a catalogue and folding it into that signature would blur what the lookup
    /// is.</summary>
    public PartnerCatalogueNames WithPrimaryContact(ContactAggregate? primaryContact) =>
        new(_names, primaryContact, SpokenLanguageIds);

    /// <summary>Returns these names carrying the partner's derived language ids. Separate from <see cref="From"/>
    /// on the same terms as the primary contact: the ids are not a catalogue lookup's output, they are the
    /// answer to a question about contacts.</summary>
    public PartnerCatalogueNames WithSpokenLanguages(IReadOnlyCollection<Guid> spokenLanguageIds) =>
        new(_names, PrimaryContact, spokenLanguageIds);

    /// <summary>Folds every catalogue into one id → name map, so a caller never has to say which catalogue it is
    /// asking about. The five sets are disjoint by construction — one lookup per catalogue, each against its own
    /// table, each returning distinct rows — and <c>Add</c> holds them to it rather than letting a later pair
    /// overwrite an earlier one. Served areas and judgements both point at program areas and are therefore
    /// resolved by a *single* lookup upstream, which is what keeps that pair from arriving here twice.</summary>
    public static PartnerCatalogueNames From(params IEnumerable<(Guid Id, string Name)>[] catalogues)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, name) in catalogues.SelectMany(c => c))
        {
            names.Add(id, name);
        }

        return new PartnerCatalogueNames(names);
    }

    /// <summary>
    /// The name for a reference, falling back to the id when the row is missing.
    /// <para>
    /// A missing row should be impossible — every reference is an FK, so the database refuses to orphan one.
    /// If it happens anyway the read still answers, carrying the bare id as its own name: visibly wrong rather
    /// than a <c>500</c> on a query, and the id is the one piece of truth left to show.
    /// </para>
    /// </summary>
    public string NameFor(Guid id) => _names.TryGetValue(id, out var name) ? name : id.ToString();
}
