using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins the two write slices to the same profile rules.
/// <para>
/// The commands are duplicated on purpose — a slice owns its inbound shape and the two are meant to diverge —
/// but the RULES are logic that must stay identical. This asserts that they do, over the fields the two slices
/// share, by running each case through both validators and comparing the set of fields that complained.
/// </para>
/// <para>
/// Out of scope by construction: <c>Status</c> exists only on create, and the compliance fields belong to their
/// own slice.
/// </para>
/// </summary>
public class PartnerProfileRuleConsistencyTests
{
    private static readonly string[] SharedFields =
    [
        nameof(CreatePartnerCommand.Name),
        nameof(CreatePartnerCommand.PartnerTypeId),
        nameof(CreatePartnerCommand.Email),
        nameof(CreatePartnerCommand.Phone),
        nameof(CreatePartnerCommand.Website),
        nameof(CreatePartnerCommand.AddressLine1),
        nameof(CreatePartnerCommand.AddressLine2),
        nameof(CreatePartnerCommand.AddressCityId),
        nameof(CreatePartnerCommand.AddressState),
        nameof(CreatePartnerCommand.AddressPostalCode),
        nameof(CreatePartnerCommand.AddressCountryId),
    ];

    private static void AssertSameVerdict(
        Func<CreatePartnerCommand, CreatePartnerCommand> mutateCreate,
        Func<UpdatePartnerCommand, UpdatePartnerCommand> mutateUpdate)
    {
        var createResult = new CreatePartnerCommandValidator()
            .Validate(mutateCreate(PartnerTestData.ValidCreateCommand()));
        var updateResult = new UpdatePartnerCommandValidator()
            .Validate(mutateUpdate(PartnerTestData.ValidUpdateCommand(Guid.NewGuid())));

        Assert.Equal(Complaints(createResult), Complaints(updateResult));
    }

    private static string[] Complaints(ValidationResult result) =>
        result.Errors
            .Select(e => e.PropertyName)
            .Where(SharedFields.Contains)
            .Distinct()
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

    private static CreatePartnerCommand Bare(CreatePartnerCommand c) => c with
    {
        Phone = null,
        Website = null,
        AddressLine1 = null,
        AddressLine2 = null,
        AddressCityId = null,
        AddressState = null,
        AddressPostalCode = null,
        AddressCountryId = null,
    };

    private static UpdatePartnerCommand Bare(UpdatePartnerCommand u) => u with
    {
        Phone = null,
        Website = null,
        AddressLine1 = null,
        AddressLine2 = null,
        AddressCityId = null,
        AddressState = null,
        AddressPostalCode = null,
        AddressCountryId = null,
    };

    [Fact]
    public void CoreOnly_Agrees() => AssertSameVerdict(Bare, Bare);

    [Fact]
    public void MissingName_Agrees() =>
        AssertSameVerdict(c => c with { Name = string.Empty }, u => u with { Name = string.Empty });

    [Fact]
    public void MissingPartnerType_Agrees() =>
        AssertSameVerdict(c => c with { PartnerTypeId = null }, u => u with { PartnerTypeId = null });

    [Fact]
    public void MissingEmail_Agrees() =>
        AssertSameVerdict(c => c with { Email = null }, u => u with { Email = null });

    [Fact]
    public void MalformedPhone_Agrees() =>
        AssertSameVerdict(c => c with { Phone = "not-a-phone" }, u => u with { Phone = "not-a-phone" });

    [Fact]
    public void CityWithoutCountry_Agrees() =>
        AssertSameVerdict(
            c => c with { AddressCityId = Guid.NewGuid(), AddressCountryId = null },
            u => u with { AddressCityId = Guid.NewGuid(), AddressCountryId = null });

    [Fact]
    public void CountryWithoutLine1_Agrees() =>
        AssertSameVerdict(
            c => c with { AddressLine1 = null },
            u => u with { AddressLine1 = null });

    [Fact]
    public void OverlongWebsite_Agrees()
    {
        var tooLong = new string('a', Partner.MaxWebsiteLength + 1);

        AssertSameVerdict(c => c with { Website = tooLong }, u => u with { Website = tooLong });
    }
}
