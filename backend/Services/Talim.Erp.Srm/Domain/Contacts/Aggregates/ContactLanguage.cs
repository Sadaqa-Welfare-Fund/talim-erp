namespace Talim.Erp.Srm.Domain.Contacts.Aggregates;

/// <summary>
/// A contact ↔ language reference — a link child entity of the Contact aggregate carrying only the
/// foreign-key id (reference-by-id; Contact never navigates into the Language aggregate). Persisted in its
/// own join table with an FK to the Languages table, giving referential integrity.
/// </summary>
public sealed class ContactLanguage
{
    private ContactLanguage()
    {
    }

    public ContactLanguage(Guid languageId) => LanguageId = languageId;

    public Guid LanguageId { get; private set; }
}
