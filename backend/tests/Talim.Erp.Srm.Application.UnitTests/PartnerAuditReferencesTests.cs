using Moq;
using Talim.Erp.SharedKernel.Auditing;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Partners.Enums;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

// The full partner read names who created it, who last edited it and who moved its due diligence — the same
// { id, name } shape the approval and MoU actors already carry. The audit columns are strings stamped by the
// interceptor; anything that does not parse as a user id (a system write) reads as no actor, never a throw.
public sealed class PartnerAuditReferencesTests
{
    private static readonly DateTimeOffset Now = PartnerTestData.DefaultNow;

    private readonly Dictionary<Guid, string> _directory = [];
    private List<Guid> _requestedUserIds = [];

    private PartnerCatalogueNameResolver Resolver()
    {
        var users = new Mock<IUserDisplayNameDirectory>();
        users.Setup(u => u.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<Guid>, CancellationToken>((ids, _) => _requestedUserIds = ids.ToList())
            .ReturnsAsync(() => _requestedUserIds
                .Where(_directory.ContainsKey)
                .ToDictionary(id => id, id => _directory[id]));

        var contacts = new Mock<IContactRepository>();
        contacts.Setup(r => r.ListSpokenLanguageIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        return new PartnerCatalogueNameResolver(
            EmptyCatalogue<ICountryRepository>(), EmptyCatalogue<ICityRepository>(),
            EmptyCatalogue<ILanguageRepository>(), contacts.Object, EmptyCatalogue<IProgramAreaRepository>(),
            EmptyCatalogue<IRedFlagRepository>(), EmptyCatalogue<IPartnerTypeRepository>(), users.Object,
            new Mock<ITagRepository>().Object);
    }

    private static T EmptyCatalogue<T>() where T : class
    {
        // Every catalogue repository answers ListByIdsAsync; DefaultValue.Mock would hand back null tasks, so
        // set the one call each needs to an empty list through the shared catalogue contract.
        var mock = new Mock<T> { DefaultValueProvider = new EmptyListByIdsProvider() };
        return mock.Object;
    }

    private Guid Named(string name)
    {
        var id = Guid.NewGuid();
        _directory[id] = name;
        return id;
    }

    private static void StampAudit(PartnerAggregate partner, string? createdBy, DateTimeOffset? modifiedOn, string? modifiedBy)
    {
        var type = typeof(AuditableEntity<Guid>);
        type.GetProperty(nameof(IAuditable.CreatedBy))!.SetValue(partner, createdBy);
        type.GetProperty(nameof(IAuditable.LastModifiedOnUtc))!.SetValue(partner, modifiedOn);
        type.GetProperty(nameof(IAuditable.LastModifiedBy))!.SetValue(partner, modifiedBy);
    }

    private async Task<Talim.Erp.Srm.Application.DTOs.PartnerDto> Read(PartnerAggregate partner) =>
        PartnerMappers.ToDto(partner, await Resolver().ResolveAsync(partner, null, CancellationToken.None));

    [Fact]
    public async Task CreatedBy_IsNamed()
    {
        var creator = Named("Jane Doe");
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        StampAudit(partner, creator.ToString(), null, null);

        var dto = await Read(partner);

        Assert.Equal(creator, dto.CreatedBy!.Id);
        Assert.Equal("Jane Doe", dto.CreatedBy.Name);
    }

    [Fact]
    public async Task LastModified_CarriesWhenAndANamedWho()
    {
        var editor = Named("Omar Ali");
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        StampAudit(partner, null, Now.AddDays(2), editor.ToString());

        var dto = await Read(partner);

        Assert.Equal(Now.AddDays(2), dto.LastModifiedOnUtc);
        Assert.Equal(editor, dto.LastModifiedBy!.Id);
        Assert.Equal("Omar Ali", dto.LastModifiedBy.Name);
    }

    [Fact]
    public async Task NeverEdited_HasNoLastModified()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);

        var dto = await Read(partner);

        Assert.Null(dto.LastModifiedOnUtc);
        Assert.Null(dto.LastModifiedBy);
    }

    [Fact]
    public async Task AnAuditIdThatIsNotAUser_ReadsAsNoActor()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        StampAudit(partner, "system", Now, "system");

        var dto = await Read(partner);

        Assert.Null(dto.CreatedBy);
        Assert.Null(dto.LastModifiedBy);
    }

    [Fact]
    public async Task DueDiligenceChange_CarriesWhenAndANamedWho()
    {
        var reviewer = Named("Sara Khan");
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now.AddDays(1), reviewer);

        var dto = await Read(partner);

        Assert.Equal(Now.AddDays(1), dto.DueDiligenceChangedOnUtc);
        Assert.Equal(reviewer, dto.DueDiligenceChangedBy!.Id);
        Assert.Equal("Sara Khan", dto.DueDiligenceChangedBy.Name);
    }

    [Fact]
    public async Task AllActors_AreAskedForInOneLookup()
    {
        var creator = Named("Jane Doe");
        var editor = Named("Omar Ali");
        var reviewer = Named("Sara Khan");
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, reviewer);
        StampAudit(partner, creator.ToString(), Now, editor.ToString());

        await Read(partner);

        Assert.Equivalent(new[] { creator, editor, reviewer }, _requestedUserIds);
    }

    private sealed class EmptyListByIdsProvider : DefaultValueProvider
    {
        protected override object GetDefaultValue(Type type, Mock mock)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var inner = type.GetGenericArguments()[0];
                var empty = inner.IsGenericType
                    ? Activator.CreateInstance(typeof(List<>).MakeGenericType(inner.GetGenericArguments()[0]))
                    : null;
                return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(inner).Invoke(null, [empty])!;
            }

            return type.IsValueType ? Activator.CreateInstance(type)! : null!;
        }
    }
}
