using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.UpdateProject;

/// <summary>Loads the project, full-replaces its editable detail slice via <c>SetDetails</c>, persists. Verifies
/// the partner exists and, when one is supplied, that the manager id names an active user in the identity mirror
/// (both validation failures, not DB errors) — the same rules create applies. An omitted manager clears the
/// reference and is not checked. An omitted priority keeps the current one. Tags are full-replaced too (omitted
/// clears them): each must exist, and a retired one may be kept but not newly added.</summary>
public sealed class UpdateProjectCommandHandler(
    IProjectRepository repository, IPartnerRepository partners, ICityRepository cities,
    IProjectCatalogueNameResolver names, IUserDirectory users, TimeProvider timeProvider,
    IAggregateChangeProbe changes,
    ITagRepository tags)
    : IRequestHandler<UpdateProjectCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(UpdateProjectCommand request, CancellationToken ct)
    {
        // GetWithTagsAsync, never GetByIdAsync: SetTags diffs against what is held, so a project loaded without
        // its links would re-insert every kept tag and fail rule A on a retired one it already carries.
        var project = await repository.GetWithTagsAsync(request.Id, ct);
        if (project is null)
        {
            return Result<ProjectDto>.NotFound();
        }

        if (!await partners.ExistsAsync(request.PartnerId!.Value, ct))
        {
            return Result<ProjectDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.PartnerId),
                ErrorMessage = "The partner id does not exist.",
            });
        }

        // Only a MOVE to another partner is held to the usability gate. Keeping the partner a project already has is
        // always allowed: a partner suspended or un-approved after the project began must not freeze every later
        // edit of that project (title, dates, manager) behind a decision about the partner.
        if (request.PartnerId!.Value != project.PartnerId
            && !await partners.IsAssignableToNewProjectsAsync(request.PartnerId!.Value, ct))
        {
            return Result<ProjectDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.PartnerId),
                ErrorMessage = "The partner cannot be used on new projects: it must be active and approved for new projects.",
            });
        }

        // The country is immutable on an edit, so the coherence check runs against the LOADED row's
        // country, not a request field. Optional: an absent city clears the reference and costs no query.
        if (request.CityId is { } cityId
            && !await cities.ExistsInCountryAsync(cityId, project.CountryId, ct))
        {
            return Result<ProjectDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.CityId),
                ErrorMessage = "The city id does not name a city of the project's country.",
            });
        }

        // Before any setter runs: a rejected manager must leave the project untouched. Only a new or changed manager
        // must be active — keeping one who was deactivated or deleted since must not freeze every other edit.
        if (request.ManagerUserId is { } managerUserId
            && managerUserId != project.ManagerUserId
            && !await users.IsActiveUserAsync(managerUserId, ct))
        {
            return Result<ProjectDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.ManagerUserId),
                ErrorMessage = "The manager user id does not name an active user.",
            });
        }

        // Held = what the loaded project carries, so a retired tag it already has survives the edit.
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: project.TagIds, ct) is { } tagError)
        {
            return Result<ProjectDto>.Invalid(tagError);
        }

        // Blank is absent, not invalid: the validator's membership rule is skipped for a blank value, so
        // defaulting on null alone would hand `""` to FromName and turn a cleared field into a 500. Absent
        // keeps what the project already carries.
        var priority = string.IsNullOrWhiteSpace(request.Priority)
            ? project.Priority
            : SmartEnum<ProjectPriority>.FromName(request.Priority, ignoreCase: true);

        project.SetDetails(
            request.Title, priority, request.PartnerId!.Value, request.CityId, request.Description,
            request.ManagerUserId, request.TargetQty, request.BeneficiaryCount, timeProvider.GetUtcNow());
        project.SetPeriod(request.StartDate!.Value, request.EndDate);
        project.SetTags(request.TagIds);

        // After the setters, before the write is staged. RecordUpdated drops ManagerUserId from what it is
        // handed: SetDetails raises its own event when the manager moves, so a reassignment alone must not
        // produce a second line.
        project.RecordUpdated(timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(project));

        await repository.UpdateAsync(project, ct);

        var catalogueNames = await names.ResolveAsync(project, ct);
        return Result<ProjectDto>.Success(ProjectMappers.ToDto(project, catalogueNames, timeProvider.GetUtcNow()));
    }
}
