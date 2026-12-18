using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// Walks the real <see cref="SrmDbContext"/> model so a new searchable root, child table or owned value object
/// cannot be added without the change capture hearing about it. Needs no database: the Npgsql model is built in
/// memory from a dummy connection string.
/// </summary>
public sealed class SearchableTypeMapTests
{
    private static SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only")
            .Options);

    [Fact]
    public void Every_searchable_root_is_mapped()
    {
        using var context = CreateContext();

        Assert.Equal(
            SrmModule.List.OrderBy(m => m.Value),
            SearchableTypeMap.Roots.Values.OrderBy(m => m.Value));
        Assert.All(SearchableTypeMap.Roots.Keys, root =>
        {
            var entityType = context.Model.FindEntityType(root);
            Assert.NotNull(entityType);
            Assert.False(entityType.IsOwned());
            Assert.True(SearchableTypeMap.IsMapped(entityType));
        });
    }

    [Fact]
    public void Every_entity_with_fk_to_a_root_is_mapped_or_ignored_with_reason()
    {
        using var context = CreateContext();
        var roots = SearchableTypeMap.Roots.Keys.ToHashSet();

        var dependents = context.Model.GetEntityTypes()
            .Where(t => !t.IsOwned())
            .Where(t => t.GetForeignKeys().Any(fk => roots.Contains(fk.PrincipalEntityType.ClrType)))
            .ToList();

        Assert.NotEmpty(dependents);
        Assert.All(dependents, dependent =>
        {
            var mapped = SearchableTypeMap.IsMapped(dependent);
            var ignored = SearchableTypeMap.Ignored.TryGetValue(dependent.ClrType, out var reason);

            Assert.True(mapped ^ ignored, $"{dependent.DisplayName()} must be mapped xor ignored (mapped={mapped}, ignored={ignored}).");
            if (ignored)
            {
                Assert.False(string.IsNullOrWhiteSpace(reason), $"{dependent.DisplayName()} is ignored without a reason.");
            }
        });
    }

    [Fact]
    public void Every_link_reads_a_real_foreign_key_to_its_root()
    {
        using var context = CreateContext();

        Assert.Equal(8, SearchableTypeMap.Links.Count);
        Assert.All(SearchableTypeMap.Links, link =>
        {
            var entityType = context.Model.FindEntityType(link.Key);
            Assert.NotNull(entityType);

            var property = entityType.FindProperty(link.Value.OwnerForeignKey);
            Assert.NotNull(property);

            var root = SearchableTypeMap.Roots.Single(r => r.Value == link.Value.Module).Key;
            Assert.Contains(
                entityType.GetForeignKeys(),
                fk => fk.PrincipalEntityType.ClrType == root && fk.Properties.SequenceEqual([property]));
        });
    }

    [Fact]
    public void Every_ignored_type_is_a_real_entity_and_not_mapped()
    {
        using var context = CreateContext();

        Assert.All(SearchableTypeMap.Ignored.Keys, type =>
        {
            var entityType = context.Model.FindEntityType(type);
            Assert.NotNull(entityType);
            Assert.False(SearchableTypeMap.IsMapped(entityType));
        });
    }

    [Fact]
    public void Every_owned_type_of_a_root_is_mapped()
    {
        using var context = CreateContext();

        var owned = SearchableTypeMap.Roots.Keys
            .Select(root => context.Model.FindEntityType(root)!)
            .SelectMany(OwnedTypesOf)
            .ToList();

        Assert.NotEmpty(owned);
        Assert.All(owned, type => Assert.True(SearchableTypeMap.IsMapped(type), $"{type.DisplayName()} is not mapped."));
    }

    private static IEnumerable<IEntityType> OwnedTypesOf(IEntityType owner) =>
        owner.GetNavigations()
            .Where(n => n.ForeignKey.IsOwnership && n.IsOnDependent == false)
            .Select(n => n.TargetEntityType)
            .SelectMany(target => OwnedTypesOf(target).Prepend(target));
}
