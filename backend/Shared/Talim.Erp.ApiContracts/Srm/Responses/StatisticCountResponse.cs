namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// One bucket of a statistics breakdown: a value of some axis and how many rows carry it. The same record serves
/// every module and every axis — status, priority, type, risk level — so a client that can render one breakdown
/// can render all of them.
/// <para>
/// <paramref name="Id"/> is the stable machine key and the value a caller sends back as a filter: the SmartEnum
/// member name for a closed axis, the row id for a catalogue-backed one. It is the same id
/// <see cref="CatalogueItemResponse"/> carries for the same value elsewhere in the API, which is what lets a
/// client match a chip to a filter without a translation table.
/// </para>
/// <para>
/// <paramref name="Name"/> is the display name, supplied for convenience only. A client that localizes keys off
/// <paramref name="Id"/> — the names here are the domain's English display names, not translations.
/// </para>
/// </summary>
public sealed record StatisticCountResponse(string Id, string Name, int Count);
