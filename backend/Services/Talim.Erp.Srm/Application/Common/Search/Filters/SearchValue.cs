namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>
/// One parsed filter value. A closed set: switch on the concrete type. Which ones a condition can hold is fixed by
/// its field's <see cref="SearchValueKind"/>, so a compiler never meets a mix (except <see cref="SearchIdValue"/> and
/// <see cref="SearchMeValue"/> together, on <c>responsible</c>).
/// </summary>
public abstract record SearchValue
{
    private protected SearchValue()
    {
    }
}

/// <summary>An entity or user id. Not checked for existence: an unknown id matches nothing.</summary>
public sealed record SearchIdValue(Guid Id) : SearchValue;

/// <summary>The caller (<c>me</c>), only on <c>responsible</c>; resolved against the local user id at compile time.
/// </summary>
public sealed record SearchMeValue : SearchValue
{
    public static SearchMeValue Instance { get; } = new();

    private SearchMeValue()
    {
    }
}

/// <summary>A <c>true</c>/<c>false</c> operand of <c>is</c>.</summary>
public sealed record SearchBooleanValue(bool Value) : SearchValue;

/// <summary>A calendar day; the day window (UTC) is applied when compiling.</summary>
public sealed record SearchDateValue(DateOnly Date) : SearchValue;

/// <summary>
/// A status in its stored spelling. <see cref="Type"/> null = this name on any type that has it (union);
/// set = only on that type (<c>Projects:InProgress</c>).
/// </summary>
public sealed record SearchStatusValue(SrmModule? Type, string Name) : SearchValue;

/// <summary>A priority in its stored spelling (Projects and Tasks share the names).</summary>
public sealed record SearchPriorityValue(string Name) : SearchValue;
