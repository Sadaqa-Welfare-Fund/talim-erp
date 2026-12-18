using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Documents.Enums;

namespace Talim.Erp.Srm.Application.Features.Documents.Queries.GetDocumentStatistics;

public sealed class GetDocumentStatisticsQueryHandler(
    IDocumentRepository repository, IDocumentTypeRepository documentTypes)
    : IRequestHandler<GetDocumentStatisticsQuery, Result<DocumentStatisticsDto>>
{
    private readonly IDocumentRepository _repository = repository;
    private readonly IDocumentTypeRepository _documentTypes = documentTypes;

    public async ValueTask<Result<DocumentStatisticsDto>> Handle(
        GetDocumentStatisticsQuery request, CancellationToken cancellationToken)
    {
        var counts = await _repository.GetStatisticsAsync(cancellationToken);

        // One lookup, for the one axis that has a catalogue behind it. Content type has none by design, and
        // owner kind names itself from its SmartEnum.
        var typeNames = (await _documentTypes.ListByIdsAsync(counts.ByType.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);

        IReadOnlyList<StatisticCountDto> byOwnerKind = SmartEnum<DocumentOwnerKind>.List
            .OrderBy(kind => kind.Value)
            .Select(kind => new StatisticCountDto(
                kind.Id, kind.DisplayName, counts.ByOwnerKind.TryGetValue(kind, out var count) ? count : 0))
            .ToList();

        return Result<DocumentStatisticsDto>.Success(new DocumentStatisticsDto(
            counts.Total,
            counts.Deleted,
            counts.TotalSizeBytes,
            Open(counts.ByType, typeNames),
            StoredValues(counts.ByContentType),
            byOwnerKind));
    }

    /// <summary>
    /// An open axis backed by a catalogue: only the values in use, largest first, ties broken by name so the
    /// order is total. A value whose catalogue row cannot be named falls back to its id rather than being
    /// dropped — the count is real, and dropping it would silently change what the numbers add up to.
    /// </summary>
    private static IReadOnlyList<StatisticCountDto> Open(
        IReadOnlyDictionary<Guid, int> counts, IReadOnlyDictionary<Guid, string> names) =>
        [.. counts
            .Select(entry => new StatisticCountDto(
                entry.Key.ToString(),
                names.TryGetValue(entry.Key, out var name) ? name : entry.Key.ToString(),
                entry.Value))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Name, StringComparer.Ordinal)];

    /// <summary>
    /// An open axis over values the system emitted itself — here the sniffed content type. There is nothing to
    /// resolve names against, so the stored value is carried as both id and name, and no members are seeded:
    /// completeness is a promise about a set somebody owns, and nobody owns this one.
    /// </summary>
    private static IReadOnlyList<StatisticCountDto> StoredValues(IReadOnlyDictionary<string, int> counts) =>
        [.. counts
            .Select(entry => new StatisticCountDto(entry.Key, entry.Key, entry.Value))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Name, StringComparer.Ordinal)];
}
