using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.CreateProject;

public sealed record CreateProjectCommand(
    string Title,
    Guid? ProjectTypeId,
    Guid? CampaignId,
    Guid? PartnerId,
    Guid? CountryId,
    int Year,
    bool IsOngoing,
    DateTimeOffset? StartDate,
    DateTimeOffset? EndDate,
    string? Priority,
    Guid? CurrencyId,
    decimal ExchangeRateToBase,
    Guid? CityId = null,
    string? Description = null,
    Guid? ManagerUserId = null,
    int? TargetQty = null,
    int? BeneficiaryCount = null,
    IReadOnlyList<Guid>? TagIds = null) : IRequest<Result<ProjectDto>>, ITransactional;
