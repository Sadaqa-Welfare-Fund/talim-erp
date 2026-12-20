using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartnerCompliance;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>Valid Partner inputs. The required core is the type and the email; the phone and the address are
/// supplied for the cases that want a complete profile and are optional.</summary>
internal static class PartnerTestData
{
    public static readonly Guid DefaultCountryId = Guid.NewGuid();
    public static readonly Guid DefaultCityId = Guid.NewGuid();
    public static readonly Guid DefaultPartnerTypeId = Guid.NewGuid();

    /// <summary>A name resolver that resolves nothing — every reference reads back with its id as its name.
    /// Fine for handlers, whose job is to call the resolver, not to be it: what the names actually resolve to
    /// is a database question, answered in the integration tests.</summary>
    public static Mock<IPartnerCatalogueNameResolver> NameResolver()
    {
        var resolver = new Mock<IPartnerCatalogueNameResolver>();
        // Echo whatever primary contact the handler passes back into the names bag, so a DTO assertion can see
        // the value the handler chose. This is the seam the fix turns on: the handler decides the primary, the
        // resolver is merely told. A resolver that queried for it could not be exercised this way.
        resolver
            .Setup(r => r.ResolveAsync(
                It.IsAny<Partner>(), It.IsAny<ContactAggregate?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Partner _, ContactAggregate? primary, CancellationToken _) =>
                PartnerCatalogueNames.Empty.WithPrimaryContact(primary));
        resolver
            .Setup(r => r.ResolveForListAsync(It.IsAny<IEnumerable<Partner>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerCatalogueNames.Empty);
        return resolver;
    }

    public static readonly DateTimeOffset DefaultNow = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A valid partner built from the required core. Apply the aggregate's focused setters to vary
    /// the optional profile.</summary>
    public static Partner ValidPartner(
        string name = "Acme Relief", DateTimeOffset? nowUtc = null, PartnerStatus? status = null) =>
        Partner.Create(
            name,
            nowUtc ?? DefaultNow,
            DefaultPartnerTypeId,
            EmailAddress.Create("hi@acme.org"),
            PhoneNumber.Create("+61400000000"),
            Address.Create("1 George St", null, DefaultCityId, "NSW", "2000", DefaultCountryId),
            status);

    public static CreatePartnerCommand ValidCreateCommand(string name = "Acme Relief", string? status = null) =>
        new(name,
            PartnerTypeId: DefaultPartnerTypeId,
            Email: "hi@acme.org",
            Phone: "+61400000000",
            AddressLine1: "1 George St",
            AddressCityId: DefaultCityId,
            AddressState: "NSW",
            AddressPostalCode: "2000",
            AddressCountryId: DefaultCountryId,
            Status: status);

    public static UpdatePartnerCommand ValidUpdateCommand(Guid id, string name = "New Name") =>
        new(id, name,
            PartnerTypeId: DefaultPartnerTypeId,
            Email: "ops@acme.org",
            Phone: "+61400000000",
            AddressLine1: "1 George St",
            AddressCityId: DefaultCityId,
            AddressState: "NSW",
            AddressPostalCode: "2000",
            AddressCountryId: DefaultCountryId);

    /// <summary>A valid compliance update. Only the due-diligence status is required; the rest defaults —
    /// an omitted risk level resolves to Low.</summary>
    public static UpdatePartnerComplianceCommand ValidComplianceCommand(
        Guid id, string dueDiligenceStatus = "InProgress") =>
        new(id, dueDiligenceStatus);
}
