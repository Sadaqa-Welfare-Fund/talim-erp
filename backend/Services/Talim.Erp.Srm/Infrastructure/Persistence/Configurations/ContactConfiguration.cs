using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using ContactLanguageLink = Talim.Erp.Srm.Domain.Contacts.Aggregates.ContactLanguage;
using ContactTagLink = Talim.Erp.Srm.Domain.Contacts.Aggregates.ContactTag;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class ContactConfiguration : IEntityTypeConfiguration<ContactAggregate>
{
    public void Configure(EntityTypeBuilder<ContactAggregate> builder)
    {
        builder.ToTable("Contacts");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name).HasMaxLength(300).IsRequired();
        builder.Property(c => c.JobTitle).HasMaxLength(200);

        builder.Property(c => c.Email)
            .HasConversion(email => email.Value, value => EmailAddress.Create(value))
            .HasMaxLength(EmailAddress.MaxLength).IsRequired();
        builder.Property(c => c.Phone)
            .HasConversion(phone => phone.Value, value => PhoneNumber.Create(value))
            .HasMaxLength(PhoneNumber.MaxLength).IsRequired();
        builder.Property(c => c.Whatsapp)
            .HasConversion(phone => phone!.Value, value => PhoneNumber.Create(value))
            .HasMaxLength(PhoneNumber.MaxLength);
        builder.Property(c => c.EmergencyContact)
            .HasConversion(phone => phone!.Value, value => PhoneNumber.Create(value))
            .HasMaxLength(PhoneNumber.MaxLength);

        // Activeness is a two-state flag (the Supplier precedent), a plain boolean column — not a name-mapped
        // SmartEnum. Born active.
        builder.Property(c => c.IsActive).IsRequired();

        // SmartEnums persist by name, never by ordinal: a reordered enum must not reinterpret stored rows.
        builder.Property(c => c.ContactType)
            .HasConversion(t => t!.Name, v => ContactType.FromName(v, ignoreCase: true))
            .HasMaxLength(30);
        builder.Property(c => c.PreferredChannel)
            .HasConversion(ch => ch!.Name, v => ContactChannel.FromName(v, ignoreCase: true))
            .HasMaxLength(30);

        // Country is an optional reference-by-id to the Countries catalogue (FK, no navigation). A scalar
        // rather than a link table: a contact has at most one country, which is PartnerTypeId's shape.
        builder.HasOne<Country>().WithMany().HasForeignKey(c => c.CountryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.CountryId);

        // The city is the same shape: an optional reference-by-id to the Cities catalogue. That it belongs to
        // the contact's country is the handlers' coherence check, not a constraint — the FK proves existence.
        builder.HasOne<City>().WithMany().HasForeignKey(c => c.CityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.CityId);

        // Both partner references live here and point the same way, so no reference cycle is closed and neither
        // table has to be insertable first — which is what a pointer from Partners back to Contacts would have
        // cost. SET NULL on the link is what the aggregate's doc comment promises: deleting a partner orphans
        // its contacts rather than deleting them.
        builder.HasOne<PartnerAggregate>().WithMany().HasForeignKey(c => c.PartnerId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(c => c.PartnerId);

        // The primary marker. SET NULL here too, and the two behaviours are load-bearing TOGETHER: deleting a
        // partner fires one referential action per foreign key, and only if both clear their column does the row
        // reach commit consistent. Changing either to Restrict breaks the partner delete.
        builder.HasOne<PartnerAggregate>().WithMany().HasForeignKey(c => c.PrimaryForPartnerId)
            .OnDelete(DeleteBehavior.SetNull);

        // Deliberately NO check constraint tying PrimaryForPartnerId to PartnerId, however obvious one looks.
        // Postgres never defers a CHECK, so it would be evaluated between those two referential actions — with
        // the link already null and the marker not yet — and a partner with a primary contact would become
        // deletable or not depending on trigger order. The rule is a DEFERRABLE constraint trigger, added by the
        // migration in raw SQL because EF models neither. See the change's design, D2.


        // Language references → join table (reference-by-id via link entities, FK to the Languages table).
        // Mapped through the read-only navigation rather than the backing-field name: same table, same keys,
        // same cascade — but EF can only translate a predicate over the navigation, which is what the list
        // filters need. Partner learned this the expensive way; the comment there records the same reason.
        // The backing field remains the write surface (PropertyAccessMode.Field), so nothing mutates through
        // the navigation.
        builder.HasMany(c => c.Languages)
            .WithOne()
            .HasForeignKey("ContactId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Languages).HasField("_languages").UsePropertyAccessMode(PropertyAccessMode.Field);

        // The id accessor stays ignored — it projects in memory and is not a column. Unlike the navigation
        // above, there is nothing for EF to map it to.
        builder.Ignore(c => c.LanguageIds);

        // Tag references → the shared tag-link mapping (TagLinkMapping): link rows in ContactTags, FK to Tags.
        builder.HasTags(c => c.Tags, "ContactId");

        MapValueList(builder, "_additionalEmails", "AdditionalEmails",
            (EmailAddress e) => e.Value, EmailAddress.Create);
        MapValueList(builder, "_additionalPhones", "AdditionalPhones",
            (PhoneNumber p) => p.Value, PhoneNumber.Create);
        builder.Ignore(c => c.AdditionalEmails);
        builder.Ignore(c => c.AdditionalPhones);

        builder.Ignore(c => c.DomainEvents);

        builder.HasIndex(c => c.Name);
        builder.HasIndex(c => c.IsActive);
    }

    /// <summary>
    /// Maps a collection of single-valued value objects to one jsonb column, mirroring the partner's bank
    /// accounts. The value comparer is what lets change tracking see an edit to the collection — without it a
    /// replaced list reads as unchanged and never persists.
    /// </summary>
    private static void MapValueList<T>(
        EntityTypeBuilder<ContactAggregate> builder,
        string field,
        string column,
        Func<T, string> toValue,
        Func<string, T> fromValue)
        where T : class
    {
        var comparer = new ValueComparer<List<T>>(
            (a, b) => (a ?? new List<T>()).SequenceEqual(b ?? new List<T>()),
            c => c.Aggregate(0, (hash, v) => HashCode.Combine(hash, v.GetHashCode())),
            c => c.ToList());

        builder.Property<List<T>>(field)
            .HasColumnName(column)
            .HasConversion(
                v => JsonSerializer.Serialize(v.Select(toValue).ToList(), (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null)!
                    .Select(fromValue).ToList())
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .Metadata.SetValueComparer(comparer);
    }
}

/// <summary>Join-table config for the contact ↔ language link entity: composite PK (ContactId + LanguageId)
/// and an FK to the Languages table for referential integrity (no inverse navigation).</summary>
public sealed class ContactLanguageConfiguration : IEntityTypeConfiguration<ContactLanguageLink>
{
    public void Configure(EntityTypeBuilder<ContactLanguageLink> builder)
    {
        builder.ToTable("ContactLanguages");
        builder.HasKey("ContactId", nameof(ContactLanguageLink.LanguageId));
        builder.HasOne<Language>().WithMany().HasForeignKey(cl => cl.LanguageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(cl => cl.LanguageId);
    }
}

/// <summary>Join-table config for the contact ↔ tag link, through the shared tag-link mapping: composite PK
/// (ContactId + TagId) and an FK to the Tags table.</summary>
public sealed class ContactTagConfiguration : IEntityTypeConfiguration<ContactTagLink>
{
    public void Configure(EntityTypeBuilder<ContactTagLink> builder) => builder.IsTagLink("ContactTags", "ContactId");
}
