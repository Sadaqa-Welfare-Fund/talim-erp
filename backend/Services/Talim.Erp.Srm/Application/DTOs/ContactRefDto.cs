namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A contact referenced from somewhere else — its id and its name, nothing more. Enough to render the
/// reference without a second call, on the same terms as <see cref="PartnerRefDto"/>.
/// </summary>
public sealed record ContactRefDto(Guid Id, string Name);
