using Ardalis.SmartEnum;
using Talim.Erp.Srm.Application.Common.Search.Filters;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>
/// The statuses each type stores, in stored spelling with their display names: the domain SmartEnums for Partners,
/// Campaigns, Projects and Tasks, and the literal <c>Active</c>/<c>Inactive</c> the projection writes for Contacts
/// (spec §4.2). Notes and Documents have none. The one table the filter parser, the facets, the field descriptions
/// and the hits all read, so a status-bearing type is added here once.
/// </summary>
public static class SearchStatusCatalog
{
    public const string ContactActive = "Active";
    public const string ContactInactive = "Inactive";

    private const char Qualifier = ':';

    /// <summary>Every type that has statuses, with its statuses in domain order.</summary>
    public static IReadOnlyDictionary<SrmModule, IReadOnlyList<SearchNamedValue>> Statuses { get; } =
        new Dictionary<SrmModule, IReadOnlyList<SearchNamedValue>>
        {
            [SrmModule.Partners] = Members<PartnerStatus>(s => s.DisplayName),
            [SrmModule.Contacts] =
            [
                new SearchNamedValue(ContactActive, ContactActive),
                new SearchNamedValue(ContactInactive, ContactInactive),
            ],
            [SrmModule.Campaigns] = Members<CampaignStatus>(s => s.DisplayName),
            [SrmModule.Projects] = Members<ProjectStatus>(s => s.DisplayName),
            [SrmModule.Tasks] = Members<TaskItemStatus>(s => s.DisplayName),
        };

    /// <summary>Every type that has statuses, with its status names in stored spelling (domain order).</summary>
    public static IReadOnlyDictionary<SrmModule, IReadOnlyList<string>> ByType { get; } =
        Statuses.ToDictionary(
            pair => pair.Key, IReadOnlyList<string> (pair) => [.. pair.Value.Select(s => s.Name)]);

    /// <summary>The display name of a stored status of <paramref name="type"/>. Null when the type has no status or
    /// the value is not one of its members (stored spelling, matched exactly).</summary>
    public static string? DisplayName(SrmModule type, string? status) =>
        status is not null && Statuses.TryGetValue(type, out var statuses)
            ? statuses.FirstOrDefault(s => string.Equals(s.Name, status, StringComparison.Ordinal))?.DisplayName
            : null;

    /// <summary>
    /// Resolves a filter value against the types a field applies to. Unqualified (<c>Active</c>): valid when any of
    /// <paramref name="applicableTypes"/> has the name; resolves with a null type (union). Qualified
    /// (<c>Projects:InProgress</c>): the type must be one of <paramref name="applicableTypes"/> and have the name.
    /// Names and types match case-insensitively and resolve to their stored spelling. On failure
    /// <paramref name="error"/> says why.
    /// </summary>
    public static bool TryResolve(
        string raw, IReadOnlyCollection<SrmModule> applicableTypes, out SearchStatusValue? value, out string? error)
    {
        value = null;
        var separator = raw.IndexOf(Qualifier, StringComparison.Ordinal);

        if (separator < 0)
        {
            var canonical = applicableTypes
                .Where(ByType.ContainsKey)
                .SelectMany(type => ByType[type])
                .FirstOrDefault(name => string.Equals(name, raw, StringComparison.OrdinalIgnoreCase));
            if (canonical is null)
            {
                error = $"'{SearchFilterEcho.Echo(raw)}' is not a status of any type. Valid statuses: {AllNames(applicableTypes)}.";
                return false;
            }

            value = new SearchStatusValue(null, canonical);
            error = null;
            return true;
        }

        var typeName = raw[..separator];
        var statusName = raw[(separator + 1)..];

        if (!SmartEnum<SrmModule>.TryFromName(typeName, ignoreCase: true, out var type)
            || !applicableTypes.Contains(type)
            || !ByType.TryGetValue(type, out var statuses))
        {
            error = $"'{SearchFilterEcho.Echo(raw)}' is not qualified by a type that has statuses. Valid types: "
                    + $"{string.Join(", ", applicableTypes.Where(ByType.ContainsKey).Select(t => t.Name))}.";
            return false;
        }

        var qualified = statuses.FirstOrDefault(
            name => string.Equals(name, statusName, StringComparison.OrdinalIgnoreCase));
        if (qualified is null)
        {
            error = $"'{SearchFilterEcho.Echo(statusName)}' is not a status of {type.Name}. Valid statuses: {string.Join(", ", statuses)}.";
            return false;
        }

        value = new SearchStatusValue(type, qualified);
        error = null;
        return true;
    }

    private static string AllNames(IReadOnlyCollection<SrmModule> applicableTypes) =>
        string.Join(", ", applicableTypes
            .Where(ByType.ContainsKey)
            .SelectMany(type => ByType[type])
            .Distinct(StringComparer.Ordinal));

    private static IReadOnlyList<SearchNamedValue> Members<TEnum>(Func<TEnum, string> displayName)
        where TEnum : SmartEnum<TEnum> =>
        [.. SmartEnum<TEnum>.List.OrderBy(s => s.Value).Select(s => new SearchNamedValue(s.Name, displayName(s)))];
}
