using Talim.Erp.Srm.Application.Features.Projects.Commands.UpdateProject;

namespace Talim.Erp.Srm.Application.UnitTests;

public class UpdateProjectValidatorTests
{
    private readonly UpdateProjectCommandValidator _v = new();

    private static readonly DateTimeOffset Start = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static UpdateProjectCommand Cmd(
        string title = "Title", Guid? partner = null, string? priority = "High",
        bool isOngoing = false, DateTimeOffset? start = null, DateTimeOffset? end = null) =>
        new(Guid.NewGuid(), title, isOngoing, start ?? Start, isOngoing ? null : (end ?? End),
            priority, partner ?? Guid.NewGuid());

    [Fact]
    public void Valid_FixedTerm_Passes() => Assert.True(_v.Validate(Cmd()).IsValid);

    [Fact]
    public void Valid_Ongoing_Passes() => Assert.True(_v.Validate(Cmd(isOngoing: true)).IsValid);

    [Fact]
    public void MissingTitle_Fails() => Assert.False(_v.Validate(Cmd(title: "")).IsValid);

    [Fact]
    public void MissingPartner_Fails() => Assert.False(_v.Validate(Cmd(partner: Guid.Empty)).IsValid);

    [Fact]
    public void MissingStart_Fails() =>
        Assert.False(_v.Validate(new UpdateProjectCommand(Guid.NewGuid(), "Title", false, null, End, "High", Guid.NewGuid())).IsValid);

    [Fact]
    public void FixedTerm_NoEnd_Fails() =>
        Assert.False(_v.Validate(new UpdateProjectCommand(Guid.NewGuid(), "Title", false, Start, null, "High", Guid.NewGuid())).IsValid);

    [Fact]
    public void Ongoing_WithEnd_Fails() =>
        Assert.False(_v.Validate(new UpdateProjectCommand(Guid.NewGuid(), "Title", true, Start, End, "High", Guid.NewGuid())).IsValid);

    [Fact]
    public void EndBeforeStart_Fails() =>
        Assert.False(_v.Validate(new UpdateProjectCommand(Guid.NewGuid(), "Title", false, End, Start, "High", Guid.NewGuid())).IsValid);

    [Fact]
    public void BadPriority_Fails() => Assert.False(_v.Validate(Cmd(priority: "Nonsense")).IsValid);

    [Fact]
    public void OmittedPriority_Passes() => Assert.True(_v.Validate(Cmd(priority: null)).IsValid);
}
