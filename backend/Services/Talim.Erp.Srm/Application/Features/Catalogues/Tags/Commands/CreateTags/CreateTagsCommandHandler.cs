using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Commands.CreateTags;

/// <summary>Bulk-creates tags with skip-existing de-duplication in a single transaction.</summary>
public sealed class CreateTagsCommandHandler(ITagRepository repository)
    : IRequestHandler<CreateTagsCommand, Result>
{
    private readonly ITagRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateTagsCommand request, CancellationToken cancellationToken)
    {
        var distinctNames = request.Names
            .Select(n => n.Trim())
            .Where(n => n.Length > 0)
            .GroupBy(n => n.ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        if (distinctNames.Count == 0)
        {
            return Result.Success();
        }

        var existing = await _repository.ListAsync(new TagsByNamesSpecification(distinctNames), cancellationToken);
        var existingNames = existing.Select(t => t.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctNames
            .Where(n => !existingNames.Contains(n.ToLowerInvariant()))
            .Select(n => Tag.Create(n))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
