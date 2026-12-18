using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class UpdatePartnerEndpoint(IMediator mediator)
    : Endpoint<UpdatePartnerRequest, Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(PartnerApiRoutes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage));
        Tags("Partners");
        Summary(s => s.Summary =
            "Replaces a partner's profile in full. The assessment lives on PUT /api/partners/{id}/compliance.");
    }

    public override async Task<Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdatePartnerRequest req, CancellationToken ct)
    {
        var command = new UpdatePartnerCommand(
            Route<Guid>("id"),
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
            req.CountryIds,
            req.ServedProgramAreaIds,
            req.BankAccounts?
                .Select(b => new UpdatePartnerBankAccountInput(
                    b.AccountNo, b.AccountName, b.BankName, b.Branch, b.Address, b.SwiftCode, b.Iban, b.Currency, b.IsOfficial))
                .ToList(),
            req.TagIds);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
