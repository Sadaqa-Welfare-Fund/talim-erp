using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.CreateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.UpdateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaigns;

namespace Talim.Erp.Srm.Application.UnitTests;

// Stateless input rules for the Campaign write/read surface: format, the period invariant, and the initial
// status restriction. Type existence and unknown status filters are stateful — the handlers own those.
public class CampaignValidatorTests
{
    private static readonly DateTimeOffset Jan = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Feb = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly CreateCampaignCommandValidator _create = new();
    private readonly UpdateCampaignCommandValidator _update = new();
    private readonly ListCampaignsQueryValidator _list = new();

    private static CreateCampaignCommand ValidCreate() =>
        new("Winter Appeal", Guid.NewGuid(), Jan, Feb);

    [Fact]
    public void Create_Valid_Passes() => Assert.True(_create.Validate(ValidCreate()).IsValid);

    [Fact]
    public void Create_MissingName_Fails()
    {
        var result = _create.Validate(ValidCreate() with { Name = "" });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCampaignCommand.Name));
    }

    [Fact]
    public void Create_MissingType_Fails()
    {
        Assert.False(_create.Validate(ValidCreate() with { CampaignTypeId = null }).IsValid);
        Assert.False(_create.Validate(ValidCreate() with { CampaignTypeId = Guid.Empty }).IsValid);
    }

    [Fact]
    public void Create_MissingDates_Fails()
    {
        Assert.False(_create.Validate(ValidCreate() with { StartDate = null }).IsValid);
        Assert.False(_create.Validate(ValidCreate() with { EndDate = null }).IsValid);
    }

    [Fact]
    public void Create_EndBeforeStart_FailsOnEndDate()
    {
        var result = _create.Validate(ValidCreate() with { StartDate = Feb, EndDate = Jan });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCampaignCommand.EndDate));
    }

    [Fact]
    public void Create_StatusDraftOrActive_Passes()
    {
        Assert.True(_create.Validate(ValidCreate() with { Status = "Draft" }).IsValid);
        Assert.True(_create.Validate(ValidCreate() with { Status = "active" }).IsValid);
    }

    [Theory]
    [InlineData("Planned")]
    [InlineData("Completed")]
    [InlineData("Archived")]
    [InlineData("Nonsense")]
    public void Create_NonBirthOrUnknownStatus_Fails(string status)
    {
        Assert.False(_create.Validate(ValidCreate() with { Status = status }).IsValid);
    }

    [Fact]
    public void Update_Valid_Passes()
    {
        var result = _update.Validate(new UpdateCampaignCommand(Guid.NewGuid(), "Winter Appeal", Guid.NewGuid(), Jan, Feb));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Update_EndBeforeStart_Fails()
    {
        var result = _update.Validate(new UpdateCampaignCommand(Guid.NewGuid(), "Winter Appeal", Guid.NewGuid(), Feb, Jan));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCampaignCommand.EndDate));
    }

    [Fact]
    public void Update_EmptyId_Fails()
    {
        var result = _update.Validate(new UpdateCampaignCommand(Guid.Empty, "Winter Appeal", Guid.NewGuid(), Jan, Feb));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCampaignCommand.Id));
    }

    [Fact]
    public void List_NormalPaging_Passes() =>
        Assert.True(_list.Validate(new ListCampaignsQuery(PageNumber: 1, PageSize: 20)).IsValid);

    [Fact]
    public void List_OffsetOverflow_FailsOnPageNumber()
    {
        var result = _list.Validate(new ListCampaignsQuery(PageNumber: 21_474_838, PageSize: 100));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ListCampaignsQuery.PageNumber));
    }
}
