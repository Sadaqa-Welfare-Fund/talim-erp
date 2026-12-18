using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Specifications;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.ListProjects;

public sealed class ListProjectsQueryHandler(
    IProjectRepository repository, IProjectCatalogueNameResolver names, TimeProvider timeProvider)
    : IRequestHandler<ListProjectsQuery, Result<PaginationResult<ProjectListItemDto>>>
{
    public async ValueTask<Result<PaginationResult<ProjectListItemDto>>> Handle(ListProjectsQuery request, CancellationToken ct)
    {
        ProjectStatus? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && !SmartEnum<ProjectStatus>.TryFromName(request.Status, ignoreCase: true, out status))
        {
            return Invalid(nameof(request.Status), $"'{request.Status}' is not a valid ProjectStatus.");
        }
        ProjectPriority? priority = null;
        if (!string.IsNullOrWhiteSpace(request.Priority)
            && !SmartEnum<ProjectPriority>.TryFromName(request.Priority, ignoreCase: true, out priority))
        {
            return Invalid(nameof(request.Priority), $"'{request.Priority}' is not a valid ProjectPriority.");
        }

        var spec = new ProjectsListSpecification(
            request.Search, status, priority, request.CampaignIds, request.PartnerIds, request.CountryIds,
            request.ProjectTypeIds, request.From, request.To, request.PageNumber, request.PageSize, request.TagIds);

        var projects = await repository.ListAsync(spec, ct);
        var total = await repository.CountAsync(spec, ct);
        var catalogueNames = await names.ResolveForListAsync(projects, ct);

        var nowUtc = timeProvider.GetUtcNow();
        IReadOnlyCollection<ProjectListItemDto> items =
            projects.Select(p => ProjectMappers.ToListItemDto(p, catalogueNames, nowUtc)).ToList();

        return Result<PaginationResult<ProjectListItemDto>>.Success(
            new PaginationResult<ProjectListItemDto>(items, total, request.PageNumber, request.PageSize));
    }

    private static Result<PaginationResult<ProjectListItemDto>> Invalid(string id, string msg) =>
        Result<PaginationResult<ProjectListItemDto>>.Invalid(new ValidationError { Identifier = id, ErrorMessage = msg });
}
