using System.Diagnostics.CodeAnalysis;
using Talim.Erp.SharedKernel.ValueObjects;

namespace Talim.Erp.Srm.Domain.Projects.ValueObjects;

/// <summary>
/// A project's active window: a required start and an optional end. An open-ended (ongoing) project has no end.
/// The single invariant is that a <em>present</em> end is not before the start. The rule is written once here —
/// <see cref="TryCreate"/> for the validator (a 400) and <see cref="Create"/> for the mapper (throws, turned
/// into a Result.Invalid by the pipeline).
/// </summary>
public sealed class ProjectPeriod : ValueObject
{
    private ProjectPeriod(DateTimeOffset startDate, DateTimeOffset? endDate)
    {
        StartDate = startDate;
        EndDate = endDate;
    }

    public DateTimeOffset StartDate { get; }
    public DateTimeOffset? EndDate { get; }

    public static ProjectPeriod Create(DateTimeOffset startDate, DateTimeOffset? endDate)
    {
        if (!TryCreate(startDate, endDate, out var period))
        {
            throw new ArgumentException("A project's start date cannot be after its end date.", nameof(startDate));
        }

        return period;
    }

    /// <summary>The single source of truth for the period rule. Returns <c>false</c> only when the end is present
    /// and before the start; <c>true</c> with the constructed value object otherwise (a null end is always legal —
    /// an ongoing project). Validators call this instead of copying the comparison.</summary>
    public static bool TryCreate(
        DateTimeOffset startDate, DateTimeOffset? endDate, [NotNullWhen(true)] out ProjectPeriod? result)
    {
        result = null;

        if (endDate is { } end && startDate > end)
        {
            return false;
        }

        result = new ProjectPeriod(startDate, endDate);
        return true;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return StartDate;
        yield return EndDate;
    }
}
