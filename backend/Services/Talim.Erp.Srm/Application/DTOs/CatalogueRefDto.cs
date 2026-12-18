namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// A catalogue reference carried through the application layer: the stable <paramref name="Id"/>
/// (the SmartEnum code) plus its display <paramref name="Name"/>. Lets read responses self-describe
/// catalogue values without leaking domain SmartEnums into the DTOs.
/// </summary>
public sealed record CatalogueRefDto(string Id, string Name);
