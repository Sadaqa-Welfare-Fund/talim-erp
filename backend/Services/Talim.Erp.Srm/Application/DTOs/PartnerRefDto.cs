namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A partner referenced from somewhere else — its id and its name, nothing more. Enough to render the
/// reference without a second call, which is the same rule every catalogue reference follows.
/// <para>
/// Deliberately not <see cref="CatalogueRefDto"/>. That type's <c>Id</c> is a <c>string</c> because it also
/// carries SmartEnum codes, and a partner's id is a <c>Guid</c> — the value its write endpoints accept, so
/// keeping the type is what lets a client round-trip it. A partner is also not a catalogue: it has a
/// lifecycle, a status and an approval, and calling its reference a catalogue one would misname it.
/// </para>
/// <para>
/// Nothing beyond id and name belongs here. A partner's status, address and assessment are read from the
/// partner's own endpoint; widening this later is additive, narrowing it is breaking.
/// </para>
/// </summary>
public sealed record PartnerRefDto(Guid Id, string Name);
