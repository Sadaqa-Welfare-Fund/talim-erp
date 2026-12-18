using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SignPartnerMou;

/// <summary>Records a partner's MoU signature (one-way latch), stamping the current user and time.</summary>
public sealed record SignPartnerMouCommand(Guid Id)
    : IRequest<Result<PartnerDto>>, ITransactional;
