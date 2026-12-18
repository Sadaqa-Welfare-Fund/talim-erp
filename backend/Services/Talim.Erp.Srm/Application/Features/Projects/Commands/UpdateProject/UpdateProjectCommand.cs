using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.UpdateProject;

/// <summary>Full-replace of a project's editable detail slice, including the whole period (start + end via the
/// isOngoing gate). Code, status, Year, the other code-feeding refs (campaign/country/type) and money
/// (currency/rate) are not here.</summary>
public sealed record UpdateProjectCommand(
    Guid Id,
    string Title,
    bool IsOngoing,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? EndDate = null,
    string? Priority = null,
    Guid? PartnerId = null,
    Guid? CityId = null,
    string? Description = null,
    Guid? ManagerUserId = null,
    int? TargetQty = null,
    int? BeneficiaryCount = null,
    IReadOnlyList<Guid>? TagIds = null) : IRequest<Result<ProjectDto>>, ITransactional;
