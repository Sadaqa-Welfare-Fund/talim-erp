using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Round-trips the feature-local mapper: aggregate + resolved names → DTO (every catalogue reference carries
/// `{ id, name }`; judgements carry id + name + role; value objects flatten) and DTO → wire response. Guards
/// the hand-written mapping against a dropped field.
/// </summary>
public sealed class PartnerMappersTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Au = Guid.NewGuid();
    private static readonly Guid Sydney = Guid.NewGuid();
    private static readonly Guid Ke = Guid.NewGuid();
    private static readonly Guid En = Guid.NewGuid();
    private static readonly Guid Ar = Guid.NewGuid();
    private static readonly Guid Education = Guid.NewGuid();
    private static readonly Guid Health = Guid.NewGuid();
    private static readonly Guid Ngo = Guid.NewGuid();
    private static readonly Guid ComplianceIssue = Guid.NewGuid();

    /// <summary>The names the handler would have resolved. Everything except <see cref="Ke"/> — left out on
    /// purpose, to pin the fallback.</summary>
    private static PartnerCatalogueNames Names() => PartnerCatalogueNames.From(
    [
        (Au, "Australia"),
        (Sydney, "Sydney"),
        (En, "English"),
        (Ar, "Arabic"),
        (Education, "Education"),
        (Health, "Health"),
        (Ngo, "NGO"),
        (ComplianceIssue, "Compliance Issue"),
    ])
        // Derived from the partner's active contacts by the resolver, then carried here — the partner itself
        // holds no language reference for the mapper to read.
        .WithSpokenLanguages([En, Ar]);

    private static PartnerAggregate BuildPartner()
    {
        var address = Address.Create("1 King St", "Suite 2", Sydney, "NSW", "2000", Au);
        var partner = PartnerAggregate.Create(
            "Acme Relief", Now, Ngo,
            EmailAddress.Create("hi@acme.org"), PhoneNumber.Create("+61400000000"), address);

        partner.SetContactDetails(
            EmailAddress.Create("hi@acme.org"), PhoneNumber.Create("+61400000000"), address, "https://acme.org");
        partner.SetPartnerType(Ngo);
        partner.SetAssessmentScore(3.00m, Now);
        partner.SetAssessment("Solid partner", new[] { ComplianceIssue });
        partner.SetCountries(new[] { Au, Ke });
        partner.SetProgramAreaJudgements(new[]
        {
            ProgramAreaAssignment.Create(Education, ProgramAreaRole.CautionFor),
            ProgramAreaAssignment.Create(Health, ProgramAreaRole.RecommendedFor),
        });
        partner.ReplaceBankAccounts(new[]
        {
            BankAccount.Create("123", "Acme Ops", "NAB", "CBD", "1 King St", "NABAAU", "AU12", "AUD", isOfficial: true),
        });

        return partner;
    }

    [Fact]
    public void ToDto_projects_catalogue_references_with_their_names()
    {
        var dto = PartnerMappers.ToDto(BuildPartner(), Names());

        Assert.Equal("Acme Relief", dto.Name);
        Assert.Equal("hi@acme.org", dto.Email);
        Assert.Equal("+61400000000", dto.Phone);
        Assert.Equal("Medium", dto.RiskLevel.Id);
        Assert.Equal("Draft", dto.Status.Id);

        // The id stays the value a write sends back; the name is what a client renders.
        Assert.Equal(Ngo.ToString(), dto.PartnerType.Id);
        Assert.Equal("NGO", dto.PartnerType.Name);

        Assert.Equal([Au.ToString(), Ke.ToString()], dto.Countries.Select(c => c.Id));
        Assert.Equal(["English", "Arabic"], dto.Languages.Select(l => l.Name));
        Assert.Equal(["Compliance Issue"], dto.RedFlags.Select(f => f.Name));

        Assert.Contains(dto.ProgramAreaJudgements,
            p => p.Id == Education.ToString() && p.Name == "Education" && p.Role == "CautionFor");
        Assert.Contains(dto.ProgramAreaJudgements,
            p => p.Id == Health.ToString() && p.Name == "Health" && p.Role == "RecommendedFor");

        Assert.NotNull(dto.Address);
        // The city is optional on the address, and this partner supplied one.
        Assert.NotNull(dto.Address!.City);
        Assert.Equal(Sydney.ToString(), dto.Address.City!.Id);
        Assert.Equal("Sydney", dto.Address.City.Name);
        Assert.Equal(Au.ToString(), dto.Address.Country.Id);
        Assert.Equal("Australia", dto.Address.Country.Name);

        var bank = Assert.Single(dto.BankAccounts);
        Assert.Equal("123", bank.AccountNo);
        Assert.Equal("AUD", bank.Currency);
        Assert.True(bank.IsOfficial);
    }

    /// <summary>A reference whose row is missing reads back with its id as its name — visibly wrong rather than
    /// a crash. The FK makes this near-impossible; the fallback exists so a read never dies proving it.</summary>
    [Fact]
    public void ToDto_falls_back_to_the_id_when_a_name_is_missing()
    {
        var dto = PartnerMappers.ToDto(BuildPartner(), Names());   // Ke is deliberately unresolved

        var kenya = Assert.Single(dto.Countries, c => c.Id == Ke.ToString());
        Assert.Equal(Ke.ToString(), kenya.Name);
    }

    [Fact]
    public void ToResponse_carries_every_field_including_nested()
    {
        var dto = PartnerMappers.ToDto(BuildPartner(), Names());

        var response = PartnerMappers.ToResponse(dto);

        Assert.Equal(dto.Id, response.Id);
        Assert.Equal(dto.Name, response.Name);
        Assert.Equal(dto.PartnerType.Id, response.PartnerType.Id);
        Assert.Equal(dto.PartnerType.Name, response.PartnerType.Name);
        Assert.Equal(dto.Status.Id, response.Status.Id);
        Assert.Equal(dto.RiskLevel.Id, response.RiskLevel.Id);
        Assert.Equal(dto.DueDiligenceStatus.Id, response.DueDiligenceStatus.Id);
        Assert.Equal(
            dto.Countries.Select(c => (c.Id, c.Name)),
            response.Countries.Select(c => (c.Id, c.Name)));
        Assert.Equal(
            dto.Languages.Select(l => (l.Id, l.Name)),
            response.Languages.Select(l => (l.Id, l.Name)));
        Assert.Equal(
            dto.ProgramAreaJudgements.Select(p => (p.Id, p.Name, p.Role)),
            response.ProgramAreaJudgements.Select(p => (p.Id, p.Name, p.Role)));
        Assert.Equal(
            dto.RedFlags.Select(f => (f.Id, f.Name)),
            response.RedFlags.Select(f => (f.Id, f.Name)));
        Assert.Equal(dto.CreatedOnUtc, response.CreatedOnUtc);

        Assert.NotNull(response.Address);
        Assert.Equal(dto.Address!.Country.Id, response.Address!.Country.Id);
        Assert.Equal(dto.Address.Country.Name, response.Address.Country.Name);
        var bank = Assert.Single(response.BankAccounts);
        Assert.Equal(dto.BankAccounts.First().AccountNo, bank.AccountNo);
        Assert.Equal(dto.BankAccounts.First().Currency, bank.Currency);
    }

    [Fact]
    public void ToListItemDto_and_response_carry_summary_fields()
    {
        var listItem = PartnerMappers.ToListItemDto(BuildPartner(), Names());
        var response = PartnerMappers.ToListItemResponse(listItem);

        Assert.Equal("Acme Relief", listItem.Name);
        Assert.Equal(Ngo.ToString(), listItem.PartnerType.Id);
        Assert.Equal("NGO", listItem.PartnerType.Name);
        Assert.Equal("Medium", listItem.RiskLevel.Id);
        Assert.Equal("Australia", listItem.Address!.Country.Name);
        Assert.Equal(listItem.Id, response.Id);
        Assert.Equal(listItem.PartnerType.Name, response.PartnerType.Name);
        Assert.Equal(listItem.Status.Id, response.Status.Id);
        Assert.Equal(listItem.ApprovedForNewProjects, response.ApprovedForNewProjects);
    }

    /// <summary>The list row draws the onboarding timeline, so it needs the two steps the detail read
    /// already carries: due diligence and the MoU.</summary>
    [Fact]
    public void ToListItemDto_and_response_carry_onboarding_steps()
    {
        var partner = BuildPartner();
        partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, null);
        partner.SignMou(Now, byUserId: null);

        var listItem = PartnerMappers.ToListItemDto(partner, Names());
        var response = PartnerMappers.ToListItemResponse(listItem);

        Assert.Equal("Approved", listItem.DueDiligenceStatus.Id);
        Assert.True(listItem.MouSigned);
        Assert.Equal(listItem.DueDiligenceStatus.Id, response.DueDiligenceStatus.Id);
        Assert.Equal(listItem.DueDiligenceStatus.Name, response.DueDiligenceStatus.Name);
        Assert.True(response.MouSigned);
    }
}
