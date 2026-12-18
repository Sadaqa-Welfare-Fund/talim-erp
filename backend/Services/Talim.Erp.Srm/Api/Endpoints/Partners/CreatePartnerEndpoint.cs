using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class CreatePartnerEndpoint(IMediator mediator)
    : Endpoint<CreatePartnerRequest, Results<Created<PartnerResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(PartnerApiRoutes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage));
        Tags("Partners");
        Summary(s => s.Summary = "Creates a new partner.");
    }

    public override async Task<Results<Created<PartnerResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreatePartnerRequest req, CancellationToken ct)
    {
        var command = new CreatePartnerCommand(
            req.Name,
            req.PartnerTypeId,
            req.Email,
            req.Phone,
            req.Website,
            req.AddressLine1,
            req.AddressLine2,
            req.AddressCityId,
            req.AddressState,
            req.AddressPostalCode,
            req.AddressCountryId,
            req.RecommendationSummary,
            req.CountryIds,
            req.ServedProgramAreaIds,
            req.ProgramAreaJudgements?
                .Select(p => new CreatePartnerProgramAreaInput(p.ProgramAreaId, p.Role))
                .ToList(),
            req.RedFlagIds,
            req.BankAccounts?
                .Select(b => new CreatePartnerBankAccountInput(
                    b.AccountNo, b.AccountName, b.BankName, b.Branch, b.Address, b.SwiftCode, b.Iban, b.Currency, b.IsOfficial))
                .ToList(),
            req.Status,
            req.TagIds);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            // Built from the base rather than by substituting into the Get template: the template's id segment
            // carries a route constraint, so a placeholder replace would match nothing and quietly emit a
            // Location header still holding the placeholder.
            ResultStatus.Ok => TypedResults.Created(
                $"{PartnerApiRoutes.Base}/{result.Value.Id}",
                PartnerMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
