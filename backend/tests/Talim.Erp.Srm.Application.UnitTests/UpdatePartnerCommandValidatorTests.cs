using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;

namespace Talim.Erp.Srm.Application.UnitTests;

// Stateless update-partner validation. The program-area judgement rules are not here: judgements are
// assessment, and moved to the compliance slice along with their coverage (see PartnerComplianceHandlerTests).
public class UpdatePartnerCommandValidatorTests
{
    private readonly UpdatePartnerCommandValidator _validator = new();

    private ValidationResult Validate(UpdatePartnerCommand command) => _validator.Validate(command);

    [Fact]
    public void ValidCommand_Passes()
    {
        var result = Validate(PartnerTestData.ValidUpdateCommand(Guid.NewGuid()));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void EmptyId_Fails()
    {
        var result = Validate(PartnerTestData.ValidUpdateCommand(Guid.Empty));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdatePartnerCommand.Id));
    }

    [Fact]
    public void MissingPartnerType_Fails()
    {
        var result = Validate(PartnerTestData.ValidUpdateCommand(Guid.NewGuid()) with { PartnerTypeId = null });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdatePartnerCommand.PartnerTypeId));
    }

    [Fact]
    public void InvalidEmail_Fails()
    {
        var result = Validate(PartnerTestData.ValidUpdateCommand(Guid.NewGuid()) with { Email = "not-an-email" });

        Assert.False(result.IsValid);
    }
}
