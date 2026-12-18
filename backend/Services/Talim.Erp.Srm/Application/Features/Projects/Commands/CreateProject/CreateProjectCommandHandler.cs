using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Application.Features.Projects.Services;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.CreateProject;

public sealed class CreateProjectCommandHandler(
    IProjectRepository repository,
    IProjectTypeRepository projectTypes,
    ICampaignRepository campaigns,
    IPartnerRepository partners,
    ICountryRepository countries,
    ICityRepository cities,
    ICurrencyRepository currencies,
    ICampaignTypeRepository campaignTypes,
    IProjectCodeSequenceRepository sequence,
    IProjectCodeGenerator codeGenerator,
    IProjectCatalogueNameResolver names,
    IUserDirectory users,
    TimeProvider timeProvider,
    ITagRepository tags)
    : IRequestHandler<CreateProjectCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(CreateProjectCommand request, CancellationToken ct)
    {
        if (!await projectTypes.ExistsAsync(request.ProjectTypeId!.Value, ct))
        {
            return Invalid(nameof(request.ProjectTypeId), "The project type id does not exist.");
        }
        var campaign = await campaigns.GetByIdAsync(request.CampaignId!.Value, ct);
        if (campaign is null)
        {
            return Invalid(nameof(request.CampaignId), "The campaign id does not exist.");
        }
        if (!await partners.ExistsAsync(request.PartnerId!.Value, ct))
        {
            return Invalid(nameof(request.PartnerId), "The partner id does not exist.");
        }
        // Existence first, so the two failures read differently: "no such partner" is a bad id, "not usable" is a
        // partner that has not finished onboarding. The pickers already offer only usable partners; this is the
        // rule itself, so a client that skips the picker (or opens the form from the partner's own tab) gets it too.
        if (!await partners.IsAssignableToNewProjectsAsync(request.PartnerId!.Value, ct))
        {
            return Invalid(nameof(request.PartnerId), PartnerNotAssignable);
        }
        var country = await countries.ListByIdsAsync([request.CountryId!.Value], ct);
        if (country.Count == 0)
        {
            return Invalid(nameof(request.CountryId), "The country id does not exist.");
        }
        if (!await currencies.ExistsAsync(request.CurrencyId!.Value, ct))
        {
            return Invalid(nameof(request.CurrencyId), "The currency id does not exist.");
        }
        // The city is optional; when supplied it must exist AND belong to the project's country — one query
        // proving both (the city-catalogue coherence rule). An absent city costs nothing.
        if (request.CityId is { } cityId
            && !await cities.ExistsInCountryAsync(cityId, request.CountryId!.Value, ct))
        {
            return Invalid(nameof(request.CityId), "The city id does not name a city of the selected country.");
        }
        // The manager names a user in Identity, so it is checked through the cross-module IUserDirectory seam
        // rather than a repository — but it is otherwise the same rule as the five ids above. Only when supplied:
        // the reference is optional, and an absent one must not cost a query.
        if (request.ManagerUserId is { } managerUserId
            && !await users.IsActiveUserAsync(managerUserId, ct))
        {
            return Invalid(nameof(request.ManagerUserId), "The manager user id does not name an active user.");
        }

        // Before the code sequence is drawn, like every other reference check: a refused create must not burn a
        // project number. A new project holds no tags, so a retired one is refused (rule A).
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: [], ct) is { } tagError)
        {
            return Result<ProjectDto>.Invalid(tagError);
        }

        var campaignType = (await campaignTypes.ListByIdsAsync([campaign.CampaignTypeId], ct)).FirstOrDefault();
        if (campaignType is null)
        {
            return Invalid(nameof(request.CampaignId), "The campaign's type has no code.");
        }

        var period = ProjectPeriod.Create(request.StartDate!.Value, request.EndDate);
        // Blank is absent, not invalid: the validator's membership rule is skipped for a blank value, so
        // defaulting on null alone would hand `""` to FromName and turn a cleared field into a 500.
        var priority = string.IsNullOrWhiteSpace(request.Priority)
            ? ProjectPriority.Medium
            : SmartEnum<ProjectPriority>.FromName(request.Priority, ignoreCase: true);

        var seq = await sequence.GetNextForCampaignAsync(campaign.Id, ct);
        var code = codeGenerator.Compose(request.Year, campaignType.Code, country[0].Code, seq);

        var project = Project.Create(
            request.Title, code, request.Year, seq, timeProvider.GetUtcNow(),
            request.ProjectTypeId!.Value, campaign.Id, request.PartnerId!.Value, request.CountryId!.Value,
            period, priority, request.CurrencyId!.Value, request.ExchangeRateToBase,
            request.CityId, request.Description, request.ManagerUserId, request.TargetQty, request.BeneficiaryCount);
        project.SetTags(request.TagIds);

        await repository.AddAsync(project, ct);
        var catalogueNames = await names.ResolveAsync(project, ct);
        return Result<ProjectDto>.Success(ProjectMappers.ToDto(project, catalogueNames, timeProvider.GetUtcNow()));
    }

    private const string PartnerNotAssignable =
        "The partner cannot be used on new projects: it must be active and approved for new projects.";

    private static Result<ProjectDto> Invalid(string id, string msg) =>
        Result<ProjectDto>.Invalid(new ValidationError { Identifier = id, ErrorMessage = msg });
}
