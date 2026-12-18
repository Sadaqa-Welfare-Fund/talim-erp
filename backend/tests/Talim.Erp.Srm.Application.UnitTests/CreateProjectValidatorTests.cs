using Talim.Erp.Srm.Application.Features.Projects.Commands.CreateProject;

namespace Talim.Erp.Srm.Application.UnitTests;

public class CreateProjectValidatorTests
{
    private readonly CreateProjectCommandValidator _v = new(TimeProvider.System);

    private static readonly DateTimeOffset Start = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly int ValidYear = DateTimeOffset.UtcNow.Year;

    private static CreateProjectCommand Cmd(DateTimeOffset? start, DateTimeOffset? end, int? year = null) => new(
        Title: "Title",
        ProjectTypeId: Guid.NewGuid(),
        CampaignId: Guid.NewGuid(),
        PartnerId: Guid.NewGuid(),
        CountryId: Guid.NewGuid(),
        Year: year ?? ValidYear,
        IsOngoing: end is null, // ongoing exactly when no end is given (matches the XOR rule)
        StartDate: start,
        EndDate: end,
        Priority: "High",
        CurrencyId: Guid.NewGuid(),
        ExchangeRateToBase: 1m);

    [Fact]
    public void BothDates_Passes() => Assert.True(_v.Validate(Cmd(Start, End)).IsValid);

    [Fact]
    public void NoEnd_IsOngoing_Passes() => Assert.True(_v.Validate(Cmd(Start, null)).IsValid);

    [Fact]
    public void EndBeforeStart_Fails() => Assert.False(_v.Validate(Cmd(End, Start)).IsValid);

    [Fact]
    public void MissingStart_Fails() => Assert.False(_v.Validate(Cmd(null, End)).IsValid);

    [Fact]
    public void YearBelowFloor_Fails() => Assert.False(_v.Validate(Cmd(Start, End, year: 2024)).IsValid);

    [Fact]
    public void YearBeyondHorizon_Fails() =>
        Assert.False(_v.Validate(Cmd(Start, End, year: DateTimeOffset.UtcNow.Year + 11)).IsValid);
}
