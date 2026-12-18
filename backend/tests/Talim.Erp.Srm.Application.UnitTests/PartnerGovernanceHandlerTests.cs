using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerApproval;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SignPartnerMou;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Enums;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>Approval and MoU: the governance acts, each recording an actor and a moment. Due diligence is not
/// here — it is an assessment and moved to the compliance surface (see PartnerComplianceHandlerTests).</summary>
public class PartnerGovernanceHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    private PartnerAggregate Seeded()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        _repository.Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(partner);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        return partner;
    }

    [Fact]
    public async Task Approval_Approve_SetsGateAndActor()
    {
        var partner = Seeded();
        var actor = Guid.NewGuid();
        _currentUser.Setup(c => c.LocalUserId).Returns(actor);
        var handler = new SetPartnerApprovalCommandHandler(_repository.Object, new Mock<IContactRepository>().Object, TimeProvider.System, _currentUser.Object, PartnerTestData.NameResolver().Object);

        var result = await handler.Handle(new SetPartnerApprovalCommand(partner.Id, true, "Board approved"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.ApprovedForNewProjects);
        Assert.Equal(actor, result.Value.ApprovedBy!.Id);
        Assert.Equal("Board approved", result.Value.ApprovalReason);
    }

    [Fact]
    public async Task Approval_Revoke_ClearsGate()
    {
        var partner = Seeded();
        _currentUser.Setup(c => c.LocalUserId).Returns((Guid?)null);
        var handler = new SetPartnerApprovalCommandHandler(_repository.Object, new Mock<IContactRepository>().Object, TimeProvider.System, _currentUser.Object, PartnerTestData.NameResolver().Object);

        var result = await handler.Handle(new SetPartnerApprovalCommand(partner.Id, false, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.ApprovedForNewProjects);
        Assert.Null(result.Value.ApprovedBy);
    }

    [Fact]
    public async Task Approval_MissingPartner_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetWithReferencesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAggregate?)null);
        var handler = new SetPartnerApprovalCommandHandler(_repository.Object, new Mock<IContactRepository>().Object, TimeProvider.System, _currentUser.Object, PartnerTestData.NameResolver().Object);

        var result = await handler.Handle(new SetPartnerApprovalCommand(Guid.NewGuid(), true), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Mou_Sign_RecordsSignature()
    {
        var partner = Seeded();
        _currentUser.Setup(c => c.LocalUserId).Returns(Guid.NewGuid());
        var handler = new SignPartnerMouCommandHandler(_repository.Object, new Mock<IContactRepository>().Object, TimeProvider.System, _currentUser.Object, PartnerTestData.NameResolver().Object);

        var result = await handler.Handle(new SignPartnerMouCommand(partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.MouSigned);
        Assert.NotNull(result.Value.MouSignedOnUtc);
    }
}
