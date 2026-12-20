namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A user referenced from somewhere else — their id and their display name, nothing more. Enough to render the
/// reference without a second call, which is the same rule every other reference follows.
/// <para>
/// Deliberately not <see cref="CatalogueRefDto"/>, for the same reasons <see cref="PartnerRefDto"/> is not.
/// That type's <c>Id</c> is a <c>string</c> because it also carries SmartEnum codes, and a user's id is a
/// <c>Guid</c> — the value the writes accept, so keeping the type is what lets a client round-trip it. A user
/// is also not a catalogue: they live in another module entirely, behind a seam.
/// </para>
/// <para>
/// <see cref="Name"/> is non-nullable. The resolver always yields something — the display name when the mirror
/// has the row, the id as a string when it does not — so a client never has to decide what to render.
/// </para>
/// </summary>
public sealed record UserRefDto(Guid Id, string Name);
