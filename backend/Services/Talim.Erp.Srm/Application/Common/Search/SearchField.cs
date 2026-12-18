using Ardalis.SmartEnum;
using Talim.Erp.Srm.Application.Common.Search.Filters;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>
/// The filter tree's field registry (spec §4.2). <see cref="SmartEnum{TEnum}.Name"/> is the wire name. Each member
/// declares the operators it allows, the kind of value it parses and the types it applies to.
/// <para>
/// Applicability drives the complement rule: a positive operator is false on a row whose type is not in
/// <see cref="ApplicableTypes"/>, a negative one (<see cref="IsNegative"/>) true — decided by the row's type, never by
/// the column value. The compilation lives in Infrastructure, keyed by member.
/// </para>
/// </summary>
public sealed class SearchField : SmartEnum<SearchField>
{
    private static readonly SrmModule[] EveryType =
    [
        SrmModule.Campaigns, SrmModule.Partners, SrmModule.Contacts, SrmModule.Projects, SrmModule.Tasks,
        SrmModule.Notes, SrmModule.Documents,
    ];

    private static readonly SearchOperator[] Membership = [SearchOperator.In, SearchOperator.NotIn];
    private static readonly SearchOperator[] Flag = [SearchOperator.Is];
    private static readonly SearchOperator[] DateRange =
        [SearchOperator.Between, SearchOperator.Before, SearchOperator.After];

    public static readonly SearchField Status = new(
        "status", 1, SearchValueKind.Status, Membership,
        [SrmModule.Partners, SrmModule.Contacts, SrmModule.Campaigns, SrmModule.Projects, SrmModule.Tasks]);

    public static readonly SearchField Priority = new(
        "priority", 2, SearchValueKind.Priority, Membership, [SrmModule.Projects, SrmModule.Tasks]);

    public static readonly SearchField Tag = new(
        "tag", 3, SearchValueKind.Id, [SearchOperator.In, SearchOperator.All, SearchOperator.NotIn], EveryType);

    public static readonly SearchField Country = new(
        "country", 4, SearchValueKind.Id, Membership, [SrmModule.Partners, SrmModule.Contacts, SrmModule.Projects]);

    public static readonly SearchField Responsible = new(
        "responsible", 5, SearchValueKind.UserOrMe,
        [SearchOperator.In, SearchOperator.NotIn, SearchOperator.IsEmpty, SearchOperator.IsNotEmpty],
        [SrmModule.Campaigns, SrmModule.Projects, SrmModule.Tasks, SrmModule.Notes, SrmModule.Documents]);

    public static readonly SearchField Partner = new(
        "partner", 6, SearchValueKind.Id, Membership,
        [SrmModule.Contacts, SrmModule.Projects, SrmModule.Tasks, SrmModule.Notes, SrmModule.Documents]);

    public static readonly SearchField Campaign = new(
        "campaign", 7, SearchValueKind.Id, Membership,
        [SrmModule.Projects, SrmModule.Tasks, SrmModule.Notes, SrmModule.Documents]);

    public static readonly SearchField Project = new(
        "project", 8, SearchValueKind.Id, Membership, [SrmModule.Tasks, SrmModule.Notes, SrmModule.Documents]);

    public static readonly SearchField Paused = new("paused", 9, SearchValueKind.Boolean, Flag, [SrmModule.Projects]);

    public static readonly SearchField Blocked = new("blocked", 10, SearchValueKind.Boolean, Flag, [SrmModule.Tasks]);

    public static readonly SearchField Overdue = new("overdue", 11, SearchValueKind.Boolean, Flag, [SrmModule.Tasks]);

    public static readonly SearchField Due = new("due", 12, SearchValueKind.Date, DateRange, [SrmModule.Tasks]);

    public static readonly SearchField RecordType = new(
        "recordType", 13, SearchValueKind.Id, Membership,
        [SrmModule.Partners, SrmModule.Campaigns, SrmModule.Projects, SrmModule.Tasks, SrmModule.Documents]);

    public static readonly SearchField Updated = new("updated", 14, SearchValueKind.Date, DateRange, EveryType);

    public static readonly SearchField Created = new("created", 15, SearchValueKind.Date, DateRange, EveryType);

    private SearchField(
        string name, int value, SearchValueKind valueKind, IReadOnlyList<SearchOperator> operators,
        IReadOnlyList<SrmModule> applicableTypes)
        : base(name, value)
    {
        ValueKind = valueKind;
        Operators = operators;
        ApplicableTypes = applicableTypes;
    }

    /// <summary>What each value parses into.</summary>
    public SearchValueKind ValueKind { get; }

    /// <summary>The operators this field accepts; any other is a 400.</summary>
    public IReadOnlyList<SearchOperator> Operators { get; }

    /// <summary>The types this field applies to (by <c>EntityType</c>).</summary>
    public IReadOnlyList<SrmModule> ApplicableTypes { get; }

    /// <summary>Whether <paramref name="op"/> is allowed on this field.</summary>
    public bool Allows(SearchOperator op) => Operators.Contains(op);

    /// <summary>Whether this field applies to rows of <paramref name="type"/>.</summary>
    public bool AppliesTo(SrmModule type) => ApplicableTypes.Contains(type);

    /// <summary>
    /// Whether the condition is negative — <c>notIn</c>, <c>isEmpty</c>, or <c>is false</c> — and so the exact
    /// complement of its positive form: true on rows whose type this field does not apply to. Every other operator
    /// is positive (false on those rows).
    /// </summary>
    public bool IsNegative(SearchOperator op, IReadOnlyList<SearchValue> values) => op switch
    {
        SearchOperator.NotIn or SearchOperator.IsEmpty => true,
        SearchOperator.Is => values is [SearchBooleanValue { Value: false }],
        _ => false,
    };
}
