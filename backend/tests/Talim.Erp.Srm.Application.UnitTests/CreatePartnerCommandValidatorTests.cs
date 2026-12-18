using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Partners;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;

namespace Talim.Erp.Srm.Application.UnitTests;

// The single home for stateless create-partner validation. These replace the old handler-side
// invalid-input tests: format + catalogue membership are now asserted here.
public class CreatePartnerCommandValidatorTests
{
    private readonly CreatePartnerCommandValidator _validator = new();

    private ValidationResult Validate(CreatePartnerCommand command) => _validator.Validate(command);

    [Fact]
    public void ValidCommand_Passes()
    {
        var result = Validate(PartnerTestData.ValidCreateCommand() with
        {
            CountryIds = new[] { Guid.NewGuid(), Guid.NewGuid() },
            ProgramAreaJudgements = new[] { new CreatePartnerProgramAreaInput(Guid.NewGuid(), "RecommendedFor") },
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MissingName_Fails()
    {
        var result = Validate(new CreatePartnerCommand(""));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.Name));
    }

    [Fact]
    public void MissingPartnerType_FailsOnThatField()
    {
        var result = Validate(new CreatePartnerCommand("Acme"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.PartnerTypeId));
    }

    [Fact]
    public void InvalidEmail_FailsOnThatField()
    {
        var result = Validate(new CreatePartnerCommand("Acme", Email: "not-an-email"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.Email));
    }

    [Fact]
    public void MultipleInvalidFields_YieldPerFieldErrors()
    {
        var result = Validate(new CreatePartnerCommand("Acme", Email: "not-an-email"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.PartnerTypeId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.Email));
    }

    [Fact]
    public void InvalidProgramAreaRole_FailsOnThatItem()
    {
        var result = Validate(new CreatePartnerCommand("Acme", ProgramAreaJudgements: new[]
        {
            new CreatePartnerProgramAreaInput(Guid.NewGuid(), "RecommendedFor"),
            new CreatePartnerProgramAreaInput(Guid.NewGuid(), "Nonsense"),
        }));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith(nameof(CreatePartnerCommand.ProgramAreaJudgements)));
    }

    [Fact]
    public void EmptyProgramAreaId_Fails()
    {
        // Skipping an empty id in the handler's existence check is not the same as accepting it: an empty id in
        // a bare id list (countries) is dropped and the request succeeds, but an empty id inside a program-area
        // reference is a malformed reference. Rejected here, it never reaches the join table's foreign key —
        // where it used to surface as a database failure instead of a validation error.
        var result = Validate(PartnerTestData.ValidCreateCommand() with
        {
            ProgramAreaJudgements = new[] { new CreatePartnerProgramAreaInput(Guid.Empty, "RecommendedFor") },
        });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith(nameof(CreatePartnerCommand.ProgramAreaJudgements)));
    }

    [Fact]
    public void ServesAsJudgement_Fails()
    {
        // Serves is the partner's claim about itself, carried by ServedProgramAreaIds. Offering it as a
        // judgement is a category error, and the validator is what turns it into a 400 — the aggregate's guard
        // throws an exception the pipeline would surface as a 500.
        var result = Validate(PartnerTestData.ValidCreateCommand() with
        {
            ProgramAreaJudgements = new[] { new CreatePartnerProgramAreaInput(Guid.NewGuid(), "Serves") },
        });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName.StartsWith(nameof(CreatePartnerCommand.ProgramAreaJudgements)));
    }

    [Fact]
    public void ServedProgramAreaIds_AcceptsBareIds()
    {
        var result = Validate(PartnerTestData.ValidCreateCommand() with
        {
            ServedProgramAreaIds = new[] { Guid.NewGuid(), Guid.NewGuid() },
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void OnlyRequiredCore_Passes()
    {
        var result = Validate(PartnerTestData.ValidCreateCommand());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MissingRequiredCore_Fails()
    {
        var result = Validate(new CreatePartnerCommand("Acme"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.Email));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.PartnerTypeId));
        // The phone and the address are optional now — their absence is not an error.
        Assert.DoesNotContain(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.Phone));
        Assert.DoesNotContain(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.AddressLine1));
    }

    [Fact]
    public void OnlyNameTypeAndEmail_Passes()
    {
        // Every one of the six address parts, not just the anchor: the fixture also fills the state and the
        // postal code, and leaving either behind would make this a partial address — which is correctly
        // rejected, because an address's orphan parts are never dropped in silence.
        var result = Validate(PartnerTestData.ValidCreateCommand() with
        {
            Phone = null,
            AddressLine1 = null,
            AddressLine2 = null,
            AddressCityId = null,
            AddressState = null,
            AddressPostalCode = null,
            AddressCountryId = null,
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void AddressWithCountryButNoCity_Passes()
    {
        // The rule is one-directional: a city requires its country, and the reverse is fine. This is the case
        // that used to be rejected.
        var result = Validate(PartnerTestData.ValidCreateCommand() with { AddressCityId = null });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void AddressPartsWithoutTheAnchor_FailOnTheAnchor()
    {
        // No line 1 and no country: both anchor fields report, and nothing is silently dropped.
        var result = Validate(PartnerTestData.ValidCreateCommand() with
        {
            AddressLine1 = null,
            AddressCountryId = null,
        });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.AddressLine1));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.AddressCountryId));
    }

    [Fact]
    public void BirthStatusActive_Passes()
    {
        var result = Validate(PartnerTestData.ValidCreateCommand(status: "Active"));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("Suspended")]
    [InlineData("Archived")]
    [InlineData("Nonsense")]
    public void NonBirthStatus_Fails(string status)
    {
        var result = Validate(PartnerTestData.ValidCreateCommand(status: status));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreatePartnerCommand.Status));
    }
}
