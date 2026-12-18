using System.Text.Json;
using Ardalis.SmartEnum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;
using PartnerCountryLink = Talim.Erp.Srm.Domain.Partners.Aggregates.PartnerCountry;
using PartnerProgramAreaLink = Talim.Erp.Srm.Domain.Partners.Aggregates.PartnerProgramArea;
using PartnerRedFlagLink = Talim.Erp.Srm.Domain.Partners.Aggregates.PartnerRedFlag;
using PartnerTagLink = Talim.Erp.Srm.Domain.Partners.Aggregates.PartnerTag;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class PartnerConfiguration : IEntityTypeConfiguration<PartnerAggregate>
{
    public void Configure(EntityTypeBuilder<PartnerAggregate> builder)
    {
        builder.ToTable("Partners");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).HasMaxLength(300).IsRequired();
        builder.Property(p => p.Website).HasMaxLength(PartnerAggregate.MaxWebsiteLength);
        builder.Property(p => p.RecommendationSummary).HasMaxLength(2000);
        builder.Property(p => p.MouSigned).IsRequired();
        builder.Property(p => p.MouSignedOnUtc);
        builder.Property(p => p.MouSignedByUserId);
        builder.Property(p => p.ApprovedForNewProjects).IsRequired();
        builder.Property(p => p.ApprovedOnUtc);
        builder.Property(p => p.ApprovedByUserId);
        builder.Property(p => p.ApprovalReason).HasMaxLength(1000);
        builder.Property(p => p.DueDiligenceChangedOnUtc);
        builder.Property(p => p.DueDiligenceChangedByUserId);

        builder.Property(p => p.Email)
            .HasConversion(email => email.Value, value => EmailAddress.Create(value))
            .HasMaxLength(EmailAddress.MaxLength).IsRequired();
        // Nullable now, and this is where an addressless-and-phoneless partner stops being storable. EF does
        // not invoke a converter for a null value — the column is simply written as NULL — but the lambda still
        // has to be null-forgiving, because the property it reads is a PhoneNumber?.
        builder.Property(p => p.Phone)
            .HasConversion(phone => phone!.Value, value => PhoneNumber.Create(value))
            .HasMaxLength(PhoneNumber.MaxLength);

        // SmartEnums persist by name.
        builder.Property(p => p.Status)
            .HasConversion(s => s.Name, v => PartnerStatus.FromName(v, ignoreCase: true))
            .HasMaxLength(30).IsRequired();
        builder.Property(p => p.DueDiligenceStatus)
            .HasConversion(s => s.Name, v => DueDiligenceStatus.FromName(v, ignoreCase: true))
            .HasMaxLength(30).IsRequired();
        // PartnerType is a required reference-by-id to the PartnerTypes catalogue (FK, no navigation).
        builder.Property(p => p.PartnerTypeId).IsRequired();
        builder.HasOne<PartnerType>().WithMany().HasForeignKey(p => p.PartnerTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.PartnerTypeId);

        builder.Property(p => p.RiskLevel)
            .HasConversion(s => s.Name, v => RiskLevel.FromName(v, ignoreCase: true))
            .HasMaxLength(20)
            .IsRequired();

        // The stored assessment score: a mean of ratings on their own 1–5 scale, so numeric(3,2) covers it
        // exactly. Nullable and left null for a partner nobody has rated — never defaulted to zero, which is
        // not even in range.
        //
        // Indexed because the list orders by it. Without the index a sort over a paged list re-sorts the whole
        // table for every page; with it, this is the one column here whose index exists for ordering rather
        // than for filtering.
        builder.Property(p => p.AssessmentScore).HasPrecision(3, 2);
        builder.HasIndex(p => p.AssessmentScore);

        // Address owned type (inline, one per partner); its country is a reference-by-id to the Countries
        // catalogue (FK on the owned type).
        builder.OwnsOne(p => p.Address, address =>
        {
            address.Property(a => a.Line1).HasColumnName("AddressLine1").HasMaxLength(Address.MaxLineLength);
            address.Property(a => a.Line2).HasColumnName("AddressLine2").HasMaxLength(Address.MaxLineLength);
            address.Property(a => a.CityId).HasColumnName("AddressCityId");
            address.Property(a => a.State).HasColumnName("AddressState").HasMaxLength(Address.MaxPlaceNameLength);
            address.Property(a => a.PostalCode).HasColumnName("AddressPostalCode").HasMaxLength(Address.MaxPostalCodeLength);
            address.Property(a => a.CountryId).HasColumnName("AddressCountryId");
            address.HasOne<Country>().WithMany().HasForeignKey(a => a.CountryId).OnDelete(DeleteBehavior.Restrict);
            address.HasOne<City>().WithMany().HasForeignKey(a => a.CityId).OnDelete(DeleteBehavior.Restrict);
            address.HasIndex(a => a.CountryId);
            address.HasIndex(a => a.CityId);
        });
        // There is deliberately no Navigation(...).IsRequired() here — the ownership is optional, because the CLR
        // property is Address?. That makes all six Address* columns nullable, AddressLine1 and AddressCountryId
        // included. Those two requirements are enforced by Address.Create instead: a present address always
        // carries its anchor. The address as a whole is what is optional.

        // Catalogue references → join tables (reference-by-id via link entities, FK to the catalogue tables).
        // Mapped through the read-only navigations rather than the backing-field names: same tables, same keys,
        // same cascade — but EF can now translate a predicate over them, which is what the list filters need.
        // The backing field is still the write surface (PropertyAccessMode.Field), so nothing mutates through
        // the navigation.
        builder.HasMany(p => p.Countries)
            .WithOne()
            .HasForeignKey("PartnerId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Countries).HasField("_countries").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.ProgramAreas)
            .WithOne()
            .HasForeignKey("PartnerId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.ProgramAreas).HasField("_programAreas").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(p => p.RedFlags)
            .WithOne()
            .HasForeignKey("PartnerId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.RedFlags).HasField("_redFlags").UsePropertyAccessMode(PropertyAccessMode.Field);

        // Tag references → the shared tag-link mapping (TagLinkMapping): link rows in PartnerTags, FK to Tags.
        builder.HasTags(p => p.Tags, "PartnerId");

        // The id accessors stay ignored — they project in memory and are not columns. Unlike the navigations
        // above, there is nothing for EF to map them to.
        builder.Ignore(p => p.CountryIds);
        builder.Ignore(p => p.ServedProgramAreaIds);
        builder.Ignore(p => p.ProgramAreaJudgements);
        builder.Ignore(p => p.RedFlagIds);

        MapBankAccounts(builder);
        builder.Ignore(p => p.BankAccounts);

        builder.Ignore(p => p.DomainEvents);

        // Case-insensitive name uniqueness, enforced by the database rather than only checked before writing:
        // a plain unique index on "Name" is case-sensitive in Postgres, so it would admit "ACME" beside "Acme"
        // while the application treats the two as one name. PartnerTypeConfiguration carries the same block;
        // each table states its own because the reasoning is the same and the table is not.
        builder.Property<string>("NormalizedName")
            .HasMaxLength(300)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);

        builder.HasIndex("NormalizedName").IsUnique();

        // Kept, unlike the catalogue configurations which dropped theirs: that one was unique and duplicated
        // the index above, while this one is not, and it carries the list's ordering — PartnersListSpecification
        // orders by Name on both its "name" arm and its default arm.
        builder.HasIndex(p => p.Name);
        builder.HasIndex(p => p.Status);
    }

    private static void MapEnumList<TEnum>(
        EntityTypeBuilder<PartnerAggregate> builder, string field, string column, Func<string, TEnum> fromName)
        where TEnum : SmartEnum<TEnum>
    {
        var comparer = new ValueComparer<List<TEnum>>(
            (a, b) => (a ?? new List<TEnum>()).SequenceEqual(b ?? new List<TEnum>()),
            c => c.Aggregate(0, (hash, v) => HashCode.Combine(hash, v.GetHashCode())),
            c => c.ToList());

        builder.Property<List<TEnum>>(field)
            .HasColumnName(column)
            .HasConversion(
                v => JsonSerializer.Serialize(v.Select(x => x.Name).ToList(), (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null)!.Select(fromName).ToList())
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .Metadata.SetValueComparer(comparer);
    }

    private static void MapBankAccounts(EntityTypeBuilder<PartnerAggregate> builder)
    {
        var comparer = new ValueComparer<List<BankAccount>>(
            (a, b) => (a ?? new List<BankAccount>()).SequenceEqual(b ?? new List<BankAccount>()),
            c => c.Aggregate(0, (hash, v) => HashCode.Combine(hash, v.GetHashCode())),
            c => c.ToList());

        builder.Property<List<BankAccount>>("_bankAccounts")
            .HasColumnName("BankAccounts")
            .HasConversion(
                v => JsonSerializer.Serialize(v.Select(BankAccountJson.From).ToList(), (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<BankAccountJson>>(v, (JsonSerializerOptions?)null)!
                    .Select(j => j.ToDomain()).ToList())
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .Metadata.SetValueComparer(comparer);
    }

    private sealed record BankAccountJson(
        string AccountNo,
        string AccountName,
        string BankName,
        string? Branch,
        string? Address,
        string? SwiftCode,
        string? Iban,
        string Currency,
        bool IsOfficial)
    {
        public static BankAccountJson From(BankAccount account) => new(
            account.AccountNo, account.AccountName, account.BankName, account.Branch, account.Address,
            account.SwiftCode, account.Iban, account.Currency, account.IsOfficial);

        public BankAccount ToDomain() => BankAccount.Create(
            AccountNo, AccountName, BankName, Branch, Address, SwiftCode, Iban, Currency, IsOfficial);
    }
}

/// <summary>Join-table config for the partner ↔ catalogue link entities: composite PK (PartnerId + catalogue
/// id [+ role]) and an FK to the catalogue table for referential integrity (no inverse navigation).</summary>
public sealed class PartnerCountryConfiguration : IEntityTypeConfiguration<PartnerCountryLink>
{
    public void Configure(EntityTypeBuilder<PartnerCountryLink> builder)
    {
        builder.ToTable("PartnerCountries");
        builder.HasKey("PartnerId", nameof(PartnerCountryLink.CountryId));
        builder.HasOne<Country>().WithMany().HasForeignKey(pc => pc.CountryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(pc => pc.CountryId);
    }
}

public sealed class PartnerProgramAreaConfiguration : IEntityTypeConfiguration<PartnerProgramAreaLink>
{
    public void Configure(EntityTypeBuilder<PartnerProgramAreaLink> builder)
    {
        builder.ToTable("PartnerProgramAreas");
        builder.HasKey("PartnerId", nameof(PartnerProgramAreaLink.ProgramAreaId), nameof(PartnerProgramAreaLink.Role));
        // Role is a SmartEnum persisted by name; the column stays varchar(30) inside the composite key.
        builder.Property(pa => pa.Role)
            .HasConversion(r => r.Name, v => ProgramAreaRole.FromName(v, ignoreCase: true))
            .HasMaxLength(30);
        builder.HasOne<ProgramArea>().WithMany().HasForeignKey(pa => pa.ProgramAreaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(pa => pa.ProgramAreaId);
    }
}

/// <summary>Join-table config for the partner ↔ tag link, through the shared tag-link mapping: composite PK
/// (PartnerId + TagId) and an FK to the Tags table.</summary>
public sealed class PartnerTagConfiguration : IEntityTypeConfiguration<PartnerTagLink>
{
    public void Configure(EntityTypeBuilder<PartnerTagLink> builder) => builder.IsTagLink("PartnerTags", "PartnerId");
}

public sealed class PartnerRedFlagConfiguration : IEntityTypeConfiguration<PartnerRedFlagLink>
{
    public void Configure(EntityTypeBuilder<PartnerRedFlagLink> builder)
    {
        builder.ToTable("PartnerRedFlags");
        builder.HasKey("PartnerId", nameof(PartnerRedFlagLink.RedFlagId));
        builder.HasOne<RedFlag>().WithMany().HasForeignKey(pf => pf.RedFlagId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(pf => pf.RedFlagId);
    }
}
