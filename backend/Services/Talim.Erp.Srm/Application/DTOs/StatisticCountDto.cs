namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// One bucket of a statistics breakdown carried through the application layer: the stable <paramref name="Id"/>
/// of an axis value (a SmartEnum code, or a catalogue row id), its display <paramref name="Name"/>, and how many
/// rows carry it. The same record serves every module and every axis, which is what makes the statistics shape
/// one pattern rather than seven.
/// </summary>
public sealed record StatisticCountDto(string Id, string Name, int Count);
