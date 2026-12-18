namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A project referenced from somewhere else — its id and its title, nothing more. Enough to render the
/// reference without a second call, which is the same rule every catalogue reference follows.
/// <para>
/// Deliberately not <see cref="CatalogueRefDto"/>, for the same reasons <see cref="PartnerRefDto"/> and
/// <see cref="CampaignRefDto"/> are not. That type's <c>Id</c> is a <c>string</c> because it also carries
/// SmartEnum codes, and a project's id is a <c>Guid</c> — the value its write endpoints accept, so keeping the
/// type is what lets a client round-trip it.
/// </para>
/// </summary>
public sealed record ProjectRefDto(Guid Id, string Name);
