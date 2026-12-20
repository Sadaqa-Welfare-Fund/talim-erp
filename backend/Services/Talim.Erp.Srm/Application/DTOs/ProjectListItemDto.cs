namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A project as a list row shows it. The campaign, the partner and the manager are named here on the
/// same terms as the full read — all three are scalar columns on the project, so naming them joins no link table
/// and the list's shape is unchanged.
/// <para>
/// The manager costs the page nothing extra: the resolver already resolves it for every read, so withholding it
/// from the row only withheld bytes the query had already paid for. The pause actor is the one user reference
/// left off — the row carries <c>IsPaused</c>, and who paused it and why is paperwork the detail read shows,
/// the same split a task's row makes with <c>IsBlocked</c>.
/// </para></summary>
public sealed record ProjectListItemDto(
    Guid Id,
    string Code,
    int Year,
    string Title,
    CatalogueRefDto ProjectType,
    CampaignRefDto Campaign,
    PartnerRefDto Partner,
    UserRefDto? Manager,
    CatalogueRefDto Country,
    CatalogueRefDto Priority,
    CatalogueRefDto Status,
    bool IsPaused,
    bool IsDelayed,
    DateTimeOffset StartDate,
    DateTimeOffset? EndDate,
    bool IsOngoing,
    DateTimeOffset CreatedOnUtc);
