namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;

/// <summary>The dashboard's fixed windows. Seven days is the due-soon horizon for both sections; five is the
/// per-section list size. One place, so the two sections cannot drift.</summary>
public static class MeOverviewDefaults
{
    public const int DueSoonWindowDays = 7;
    public const int DueSoonTake = 5;
}
