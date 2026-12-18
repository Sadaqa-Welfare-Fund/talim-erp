using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins the campaign and the partner as `{ id, name }` on both project projections, through the DTO and out to
/// the wire response. Both are cross-aggregate references named the same way a catalogue reference is, and both
/// are required — neither is ever null.
/// </summary>
public sealed class ProjectMappersTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid TypeId = Guid.NewGuid();
    private static readonly Guid CampaignId = Guid.NewGuid();
    private static readonly Guid PartnerId = Guid.NewGuid();
    private static readonly Guid CountryId = Guid.NewGuid();
    private static readonly Guid CurrencyId = Guid.NewGuid();

    /// <summary>The names the handler's resolver would have produced. <see cref="CurrencyId"/> is left out on
    /// purpose, to pin the fallback.</summary>
    private static ProjectCatalogueNames Names() => ProjectCatalogueNames.From(
    [
        (TypeId, "Water & Sanitation"),
        (CampaignId, "Ramadan 2026"),
        (PartnerId, "Acme Relief"),
        (CountryId, "Yemen"),
    ]);

    private static ProjectAggregate BuildProject() => ProjectAggregate.Create(
        "Winter Shelter", "2026-WAS-YEM-01", 2026, 1, Now, TypeId, CampaignId, PartnerId, CountryId,
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
        ProjectPriority.High, CurrencyId, 1.5m);

    private static readonly Guid ManagerId = Guid.NewGuid();

    private static ProjectAggregate BuildManagedProject() => ProjectAggregate.Create(
        "Winter Shelter", "2026-WAS-YEM-01", 2026, 1, Now, TypeId, CampaignId, PartnerId, CountryId,
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
        ProjectPriority.High, CurrencyId, 1.5m, managerUserId: ManagerId);

    /// <summary>The same names, plus the manager the seam resolved for the page.</summary>
    private static ProjectCatalogueNames NamesWithManager() => ProjectCatalogueNames.From(
    [
        (TypeId, "Water & Sanitation"),
        (CampaignId, "Ramadan 2026"),
        (PartnerId, "Acme Relief"),
        (CountryId, "Yemen"),
    ],
    [
        (ManagerId, "Ana Souza"),
    ]);

    [Fact]
    public void ToDto_CarriesCampaignAndPartnerAsIdAndName()
    {
        var dto = ProjectMappers.ToDto(BuildProject(), Names(), Now);

        Assert.Equal(CampaignId, dto.Campaign.Id);
        Assert.Equal("Ramadan 2026", dto.Campaign.Name);
        Assert.Equal(PartnerId, dto.Partner.Id);
        Assert.Equal("Acme Relief", dto.Partner.Name);
    }

    [Fact]
    public void ToListItemDto_CarriesCampaignAndPartnerAsIdAndName()
    {
        var dto = ProjectMappers.ToListItemDto(BuildProject(), Names(), Now);

        Assert.Equal(CampaignId, dto.Campaign.Id);
        Assert.Equal("Ramadan 2026", dto.Campaign.Name);
        Assert.Equal(PartnerId, dto.Partner.Id);
        Assert.Equal("Acme Relief", dto.Partner.Name);
    }

    /// <summary>The id a read returns is the id a write accepts, so a client can round-trip it unchanged.</summary>
    [Fact]
    public void ToResponse_CarriesTheIdsTheWritesAccept()
    {
        var response = ProjectMappers.ToResponse(ProjectMappers.ToDto(BuildProject(), Names(), Now));

        Assert.Equal(CampaignId, response.Campaign.Id);
        Assert.Equal("Ramadan 2026", response.Campaign.Name);
        Assert.Equal(PartnerId, response.Partner.Id);
        Assert.Equal("Acme Relief", response.Partner.Name);
    }

    [Fact]
    public void ToListItemResponse_CarriesCampaignAndPartner()
    {
        var response = ProjectMappers.ToListItemResponse(ProjectMappers.ToListItemDto(BuildProject(), Names(), Now));

        Assert.Equal(CampaignId, response.Campaign.Id);
        Assert.Equal("Ramadan 2026", response.Campaign.Name);
        Assert.Equal(PartnerId, response.Partner.Id);
        Assert.Equal("Acme Relief", response.Partner.Name);
    }

    /// <summary>A missing row should be impossible — both are foreign keys — so the read still answers, visibly
    /// wrong, rather than throwing on a query.</summary>
    [Fact]
    public void AnUnresolvedNameDegradesToTheId()
    {
        var dto = ProjectMappers.ToDto(BuildProject(), ProjectCatalogueNames.Empty, Now);

        Assert.Equal(CampaignId.ToString(), dto.Campaign.Name);
        Assert.Equal(PartnerId.ToString(), dto.Partner.Name);
        Assert.Equal(CampaignId, dto.Campaign.Id);
        Assert.Equal(PartnerId, dto.Partner.Id);
    }

    /// <summary>The manager is named like every other reference — resolved through the cross-module seam and
    /// folded into the same map. It is optional, so an unmanaged project carries none rather than an object with
    /// an empty id.</summary>
    [Fact]
    public void TheManagerIsNamedWhenSet_AndAbsentWhenNot()
    {
        Assert.Null(ProjectMappers.ToDto(BuildProject(), Names(), Now).Manager);

        var dto = ProjectMappers.ToDto(BuildManagedProject(), NamesWithManager(), Now);

        Assert.Equal(ManagerId, dto.Manager!.Id);
        Assert.Equal("Ana Souza", dto.Manager.Name);
    }

    /// <summary>A list row names its manager on the same terms as the full read. It costs the page nothing: the
    /// resolver already resolves it for every read, so the row was withholding bytes the query had paid for.</summary>
    [Fact]
    public void ToListItemDto_NamesTheManager()
    {
        Assert.Null(ProjectMappers.ToListItemDto(BuildProject(), Names(), Now).Manager);

        var row = ProjectMappers.ToListItemDto(BuildManagedProject(), NamesWithManager(), Now);

        Assert.Equal(ManagerId, row.Manager!.Id);
        Assert.Equal("Ana Souza", row.Manager.Name);
    }

    /// <summary>The pause actor is the one user reference a row leaves off: <c>isPaused</c> says the work is
    /// stopped, and who stopped it is the detail read's answer. The row type has no field for it at all.</summary>
    [Fact]
    public void ToListItemResponse_NamesTheManagerAndCarriesNoPauseActor()
    {
        var response = ProjectMappers.ToListItemResponse(
            ProjectMappers.ToListItemDto(BuildManagedProject(), NamesWithManager(), Now));

        Assert.Equal("Ana Souza", response.Manager!.Name);
        Assert.False(response.IsPaused);
    }
}
