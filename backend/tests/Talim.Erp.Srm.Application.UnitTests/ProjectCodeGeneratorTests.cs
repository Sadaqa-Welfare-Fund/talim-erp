using Talim.Erp.Srm.Application.Features.Projects.Services;

namespace Talim.Erp.Srm.Application.UnitTests;

public class ProjectCodeGeneratorTests
{
    [Fact]
    public void Compose_FormatsWithZeroPaddedSequence()
    {
        var code = new ProjectCodeGenerator().Compose(2026, "ram", "yem", 1);
        Assert.Equal("2026-RAM-YEM-01", code);
    }

    [Fact]
    public void Compose_TwoDigitSequence()
    {
        Assert.Equal("2026-EMR-PAK-12", new ProjectCodeGenerator().Compose(2026, "EMR", "PAK", 12));
    }
}
