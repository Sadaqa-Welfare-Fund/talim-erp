namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A campaign referenced from somewhere else — its id and its name, nothing more. Enough to render the
/// reference without a second call, which is the same rule every catalogue reference follows.
/// <para>
/// Deliberately not <see cref="CatalogueRefDto"/>, for the same reasons <see cref="PartnerRefDto"/> is not.
/// That type's <c>Id</c> is a <c>string</c> because it also carries SmartEnum codes, and a campaign's id is a
/// <c>Guid</c> — the value its write endpoints accept, so keeping the type is what lets a client round-trip it.
/// A campaign is also not a catalogue: it has a lifecycle, a status and a period, and calling its reference a
/// catalogue one would misname it.
/// </para>
/// <para>
/// Nothing beyond id and name belongs here. A campaign's status, period and manager are read from the
/// campaign's own endpoint; widening this later is additive, narrowing it is breaking.
/// </para>
/// </summary>
public sealed record CampaignRefDto(Guid Id, string Name);
