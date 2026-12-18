using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartner;
using Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartners;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Enums;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

public class PartnerQueryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<IPartnerCatalogueNameResolver> _names = PartnerTestData.NameResolver();

    [Fact]
    public async Task GetPartner_WhenMissing_ReturnsNotFound()
    {
        _repository
            .Setup(r => r.GetWithReferencesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAggregate?)null);

        var handler = new GetPartnerQueryHandler(_repository.Object, new Mock<IContactRepository>().Object, _names.Object);
        var result = await handler.Handle(new GetPartnerQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task GetPartner_WhenFound_ReturnsDto()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        _repository
            .Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(partner);

        var handler = new GetPartnerQueryHandler(_repository.Object, new Mock<IContactRepository>().Object, _names.Object);
        var result = await handler.Handle(new GetPartnerQuery(partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(partner.Id, result.Value.Id);
        Assert.Equal("Acme", result.Value.Name);
    }

    [Fact]
    public async Task ListPartners_InvalidStatus_ReturnsInvalid()
    {
        var handler = new ListPartnersQueryHandler(_repository.Object, _names.Object, new Mock<IContactRepository>().Object);

        var result = await handler.Handle(new ListPartnersQuery(Status: "Nonsense"), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task ListPartners_InvalidRiskLevel_ReturnsInvalid()
    {
        var handler = new ListPartnersQueryHandler(_repository.Object, _names.Object, new Mock<IContactRepository>().Object);

        var result = await handler.Handle(new ListPartnersQuery(RiskLevel: "Nonsense"), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task ListPartners_ReturnsPagedResultWithTotal()
    {
        var partners = new List<PartnerAggregate>
        {
            PartnerTestData.ValidPartner("Acme", Now),
            PartnerTestData.ValidPartner("Beta", Now),
        };
        _repository
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(partners);
        _repository
            .Setup(r => r.CountAsync(It.IsAny<ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(5);

        var handler = new ListPartnersQueryHandler(_repository.Object, _names.Object, new Mock<IContactRepository>().Object);
        var result = await handler.Handle(new ListPartnersQuery(PageNumber: 1, PageSize: 2), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(5, result.Value.TotalCount);
        Assert.Equal(3, result.Value.TotalPages);
    }

    /// <summary>The language filter is the one that never reaches the specification's <c>NonEmpty</c> — it is
    /// resolved against the contacts first — so the "an empty id is not a reference" rule has to hold in the
    /// handler. Asking the contacts side about a filter of empty ids would come back with nothing matched, and
    /// that reading turns an absent filter into an empty page.</summary>
    [Fact]
    public async Task ListPartners_NoLanguageFilter_IsNotResolved() =>
        await AssertLanguageFilterNotResolvedAsync(null);

    [Fact]
    public async Task ListPartners_LanguageFilter_OfNoIds_IsNotResolved() =>
        await AssertLanguageFilterNotResolvedAsync([]);

    [Fact]
    public async Task ListPartners_LanguageFilter_OfOnlyEmptyIds_IsNotResolved() =>
        await AssertLanguageFilterNotResolvedAsync([Guid.Empty]);

    private async Task AssertLanguageFilterNotResolvedAsync(IReadOnlyList<Guid>? languageIds)
    {
        var contacts = new Mock<IContactRepository>();
        _repository
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var handler = new ListPartnersQueryHandler(_repository.Object, _names.Object, contacts.Object);
        var result = await handler.Handle(
            new ListPartnersQuery(LanguageIds: languageIds), CancellationToken.None);

        Assert.True(result.IsSuccess);
        contacts.Verify(
            r => r.ListPartnerIdsSpeakingAllAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ListPartners_LanguageFilter_OfRealIds_IsResolvedThroughTheContacts()
    {
        var arabic = Guid.NewGuid();
        var contacts = new Mock<IContactRepository>();
        contacts
            .Setup(r => r.ListPartnerIdsSpeakingAllAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _repository
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var handler = new ListPartnersQueryHandler(_repository.Object, _names.Object, contacts.Object);
        var result = await handler.Handle(
            // The empty id rides along with a real one: the real one still resolves, and only it is asked about.
            new ListPartnersQuery(LanguageIds: [arabic, Guid.Empty]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        contacts.Verify(
            r => r.ListPartnerIdsSpeakingAllAsync(
                It.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { arabic })),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
