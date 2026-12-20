using Talim.Erp.Identity.Application.Features.Authorization.Commands.CreateRole;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class CreateRoleCommandValidatorTests
{
    private readonly CreateRoleCommandValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_blank_key(string key)
    {
        var result = _validator.Validate(new CreateRoleCommand(key, null));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Accepts_valid_key()
    {
        var result = _validator.Validate(new CreateRoleCommand("partner-manager", "Manages partners"));
        Assert.True(result.IsValid);
    }
}
