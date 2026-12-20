namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A partner's postal address. Line 1 and the country are the anchor; <paramref name="City"/> is the optional
/// part, so it is nullable — a partner whose city nobody recorded still has an address.
/// </summary>
public sealed record AddressDto(
  string Line1,
  string? Line2,
  CatalogueRefDto? City,
  string? State,
  string? PostalCode,
  CatalogueRefDto Country);
