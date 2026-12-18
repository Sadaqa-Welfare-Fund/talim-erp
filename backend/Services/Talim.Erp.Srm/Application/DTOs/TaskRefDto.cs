namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A task referenced from somewhere else — its id and its title, nothing more. Enough to render the reference
/// without a second call, the rule every reference in this module follows.
/// <para>
/// The label is the task's <c>Title</c>, not a <c>Name</c>. It shares that with <see cref="ProjectRefDto"/>
/// and with nothing else here, which is worth knowing when reading the resolver that builds both.
/// </para>
/// <para>
/// Deliberately not <see cref="CatalogueRefDto"/>, for the same reason <see cref="ProjectRefDto"/> and
/// <see cref="PartnerRefDto"/> are not. That type's <c>Id</c> is a <c>string</c> because it also carries
/// SmartEnum codes, and a task's id is a <c>Guid</c> — the value the write endpoints accept, so keeping the
/// type is what lets a client round-trip it.
/// </para>
/// </summary>
public sealed record TaskRefDto(Guid Id, string Name);
