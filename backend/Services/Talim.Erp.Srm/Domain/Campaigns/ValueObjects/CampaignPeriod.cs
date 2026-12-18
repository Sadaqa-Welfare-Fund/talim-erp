using System.Diagnostics.CodeAnalysis;
using Talim.Erp.SharedKernel.ValueObjects;

namespace Talim.Erp.Srm.Domain.Campaigns.ValueObjects;

/// <summary>
/// A campaign's active window: a start and an end, both required, with the single invariant that the start is
/// not after the end. The rule is written once here — <see cref="TryCreate"/> for the validator (a 400) and
/// <see cref="Create"/> for the mapper (throws, turned into a Result.Invalid by the pipeline).
/// <para>
/// Private to the campaign for now; it is promoted to the SharedKernel if and when a Project needs the same
/// window.
/// </para>
/// </summary>
public sealed class CampaignPeriod : ValueObject
{
    private CampaignPeriod(DateTimeOffset startDate, DateTimeOffset endDate)
    {
        StartDate = startDate;
        EndDate = endDate;
    }

    public DateTimeOffset StartDate { get; }
    public DateTimeOffset EndDate { get; }

    public static CampaignPeriod Create(DateTimeOffset startDate, DateTimeOffset endDate)
    {
        if (!TryCreate(startDate, endDate, out var period))
        {
            throw new ArgumentException("A campaign's start date cannot be after its end date.", nameof(startDate));
        }

        return period;
    }

    /// <summary>The single source of truth for the period rule. Returns <c>false</c> when the start is after
    /// the end; <c>true</c> with the constructed value object otherwise. Validators call this instead of
    /// copying the comparison.</summary>
    public static bool TryCreate(
        DateTimeOffset startDate, DateTimeOffset endDate, [NotNullWhen(true)] out CampaignPeriod? result)
    {
        result = null;

        if (startDate > endDate)
        {
            return false;
        }

        result = new CampaignPeriod(startDate, endDate);
        return true;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return StartDate;
        yield return EndDate;
    }
}
