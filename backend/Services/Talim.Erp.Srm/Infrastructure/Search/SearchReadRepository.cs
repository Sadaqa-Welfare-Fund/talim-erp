using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// The read side of global search (spec §3.4) over <see cref="SearchDocument"/>, plus the source tables for ancestry
/// (§3.3). Everything is composed from one base query — <see cref="Matching"/>: readable types AND every token — so
/// the type facet and the page see the identical predicate, the facet simply without the selected-type restriction.
/// The filter tree (<see cref="SearchFilterCompiler"/>) is ANDed into that same base.
/// <para>
/// Tokens match <c>TextNorm</c> (already lowercase and unaccented), escaped with
/// <see cref="StringExtensions.EscapeLikePattern"/> and compared with case-sensitive <c>LIKE</c>: a long token as a
/// substring, a short one only at a word start (text start, after a space, after a dash).
/// </para>
/// </summary>
internal sealed class SearchReadRepository(SrmDbContext db) : ISearchReadRepository
{
    private const string LikeEscape = "\\";

    private readonly SrmDbContext _db = db;

    public async Task<string?> NormalizeAsync(string text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var normalized = await _db.Database
            .SqlQuery<string>($"SELECT public.srm_search_normalize({text}) AS \"Value\"")
            .SingleAsync(ct);
        normalized = normalized.Trim();
        return normalized.Length == 0 ? null : normalized;
    }

    public async Task<SearchPage> SearchAsync(
        SearchCriteria criteria, int pageNumber, int pageSize, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        EnsureConsistent(criteria);

        if (criteria.ReadableTypes.Count == 0)
        {
            return new SearchPage([], new Dictionary<SrmModule, int>());
        }

        var matching = Matching(criteria);
        var typeCounts = await CountByTypeAsync(matching, ct);
        if (typeCounts.Count == 0 || criteria.SelectedTypes is { Count: 0 })
        {
            return new SearchPage([], typeCounts);
        }

        var rows = await Ordered(Selected(matching, criteria), criteria)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(RowColumns)
            .ToListAsync(ct);

        return new SearchPage(rows.Select(ToRow).ToList(), typeCounts);
    }

    public async Task<SearchFacetCounts> FacetsAsync(SearchCriteria criteria, int top, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentOutOfRangeException.ThrowIfLessThan(top, 1);
        EnsureConsistent(criteria);

        if (criteria.ReadableTypes.Count == 0 || criteria.SelectedTypes is { Count: 0 })
        {
            return SearchFacetCounts.Empty;
        }

        // Exactly the page's rows: the facets describe what is listed, not what the type chips could add.
        var rows = Selected(Matching(criteria), criteria);

        // Statuses differ per type, so they are only faceted when one type is selected — and only if it has any.
        IReadOnlyList<SearchKeyCount>? statuses = null;
        if (criteria.SelectedTypes is { Count: 1 } single
            && SearchStatusCatalog.ByType.ContainsKey(single.First()))
        {
            var buckets = await rows
                .Where(d => d.Status != null)
                .GroupBy(d => d.Status!)
                .Select(g => new { Key = g.Key, Count = g.Count() })
                .OrderByDescending(b => b.Count)
                .ThenBy(b => b.Key)
                .Take(top)
                .ToListAsync(ct);
            statuses = buckets.Select(b => new SearchKeyCount(b.Key, b.Count)).ToList();
        }

        // The arrays unnest server-side (Npgsql translates SelectMany over a List<Guid> column to unnest).
        var tags = await TopIdsAsync(rows.SelectMany(d => d.TagIds), top, ct);
        var countries = await TopIdsAsync(rows.SelectMany(d => d.CountryIds), top, ct);
        var responsible = await TopIdsAsync(
            rows.Where(d => d.ResponsibleUserId != null).Select(d => d.ResponsibleUserId!.Value), top, ct);

        return new SearchFacetCounts(statuses, tags, countries, responsible);
    }

    /// <summary>The top <paramref name="top"/> ids by count, ties by id ascending (Postgres <c>uuid</c> order), in
    /// one grouped query.</summary>
    private static async Task<IReadOnlyList<SearchIdCount>> TopIdsAsync(
        IQueryable<Guid> ids, int top, CancellationToken ct)
    {
        var buckets = await ids
            .GroupBy(id => id)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .OrderByDescending(b => b.Count)
            .ThenBy(b => b.Id)
            .Take(top)
            .ToListAsync(ct);
        return buckets.Select(b => new SearchIdCount(b.Id, b.Count)).ToList();
    }

    public async Task<IReadOnlyList<SearchQuickGroup>> QuickAsync(
        SearchCriteria criteria, int perType, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentOutOfRangeException.ThrowIfLessThan(perType, 1);
        EnsureConsistent(criteria);

        var selected = criteria.SelectedTypes;
        var types = criteria.ReadableTypes.Where(t => selected is null || selected.Contains(t)).ToList();
        if (types.Count == 0)
        {
            return [];
        }

        var matching = Matching(criteria);
        var counts = await CountByTypeAsync(Restricted(matching, types), ct);

        var browse = IsBrowse(criteria);
        var groups = new List<(SearchQuickGroup Group, RankedRow Best)>();
        foreach (var type in types.Where(counts.ContainsKey))
        {
            var name = type.Name;
            var ranked = await OrderedRanked(Ranked(matching.Where(d => d.EntityType == name), criteria), browse)
                .Take(perType)
                .ToListAsync(ct);

            // The facet and this query are separate statements: a row deleted in between can empty the group.
            if (ranked.Count == 0)
            {
                continue;
            }

            groups.Add((new SearchQuickGroup(type, counts[type], ranked.Select(r => ToRow(r.Row)).ToList()),
                ranked[0]));
        }

        return groups
            .OrderBy(g => g.Best, browse ? RankComparer.Updated : RankComparer.Relevance)
            .Select(g => g.Group)
            .ToList();
    }

    public async Task<SearchAncestors> GetAncestorsAsync(IReadOnlyCollection<SearchRow> rows, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var taskIds = rows.Select(r => r.TaskId).OfType<Guid>().ToHashSet();
        var projectIds = rows.Select(r => r.ProjectId).OfType<Guid>().ToHashSet();
        var contactIds = rows.Select(r => r.ContactId).OfType<Guid>().ToHashSet();

        var tasks = taskIds.Count == 0
            ? new Dictionary<Guid, SearchOwnerLinks>()
            : await _db.Tasks.AsNoTracking()
                .Where(t => taskIds.Contains(t.Id))
                .Select(t => new SearchOwnerLinks(t.Id, t.PartnerId, t.CampaignId, t.ProjectId, t.ContactId))
                .ToDictionaryAsync(l => l.Id, ct);

        // A task-owned note's chain continues through the task's own owner.
        projectIds.UnionWith(tasks.Values.Select(t => t.ProjectId).OfType<Guid>());
        contactIds.UnionWith(tasks.Values.Select(t => t.ContactId).OfType<Guid>());

        var projects = projectIds.Count == 0
            ? new Dictionary<Guid, SearchOwnerLinks>()
            : await _db.Projects.AsNoTracking()
                .Where(p => projectIds.Contains(p.Id))
                .Select(p => new SearchOwnerLinks(p.Id, p.PartnerId, p.CampaignId, null, null))
                .ToDictionaryAsync(l => l.Id, ct);

        var contacts = contactIds.Count == 0
            ? new Dictionary<Guid, SearchOwnerLinks>()
            : await _db.Contacts.AsNoTracking()
                .Where(c => contactIds.Contains(c.Id))
                .Select(c => new SearchOwnerLinks(c.Id, c.PartnerId, null, null, null))
                .ToDictionaryAsync(l => l.Id, ct);

        return new SearchAncestors(tasks, projects, contacts);
    }

    // ── Query composition ──

    /// <summary>The shared base: readable types AND every token on <c>TextNorm</c> AND the compiled filter tree
    /// (§4.3). No token = browse (all rows). Facets and pages both start here, so they can never disagree on what
    /// matches; the type facet differs only by not applying the selected-type restriction.</summary>
    private IQueryable<SearchDocument> Matching(SearchCriteria criteria)
    {
        var query = Restricted(_db.SearchDocuments.AsNoTracking(), criteria.ReadableTypes);
        foreach (var token in criteria.Tokens)
        {
            query = query.Where(TokenMatch(token, titleOnly: false));
        }

        if (criteria.Filter is { } filter)
        {
            query = query.Where(SearchFilterCompiler.Compile(filter, _db, criteria.LocalUserId, criteria.NowUtc!.Value));
        }

        return query;
    }

    private static IQueryable<SearchDocument> Selected(IQueryable<SearchDocument> query, SearchCriteria criteria) =>
        criteria.SelectedTypes is null ? query : Restricted(query, criteria.SelectedTypes);

    private static IQueryable<SearchDocument> Restricted(
        IQueryable<SearchDocument> query, IReadOnlyCollection<SrmModule> types)
    {
        var names = types.Select(t => t.Name).ToArray();
        return query.Where(d => names.Contains(d.EntityType));
    }

    private static async Task<IReadOnlyDictionary<SrmModule, int>> CountByTypeAsync(
        IQueryable<SearchDocument> query, CancellationToken ct)
    {
        var counts = await query
            .GroupBy(d => d.EntityType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return counts.ToDictionary(c => SrmModule.FromName(c.Type), c => c.Count);
    }

    private static bool IsBrowse(SearchCriteria criteria) => criteria.Tokens.Count == 0;

    /// <summary>Tokens come from the normalised query, so tokens without it are a caller bug, not browse mode; a
    /// filter without a clock reading is one too.</summary>
    private static void EnsureConsistent(SearchCriteria criteria)
    {
        if (criteria.Tokens.Count > 0 && string.IsNullOrEmpty(criteria.NormalizedQuery))
        {
            throw new ArgumentException("Search tokens require a normalized query.", nameof(criteria));
        }

        // A filter can ask about "now" (overdue); judging it against a default instant would be silently wrong.
        if (criteria.Filter is not null && criteria.NowUtc is null)
        {
            throw new ArgumentException("A search filter requires the current instant (NowUtc).", nameof(criteria));
        }
    }

    /// <summary>§3.4: relevance = exact code, title contains every token, word similarity, then the updated order;
    /// updated (and browse, whatever the sort) = <c>UpdatedOnUtc DESC, EntityType, EntityId</c>. Both unique.</summary>
    private static IOrderedQueryable<SearchDocument> Ordered(IQueryable<SearchDocument> query, SearchCriteria criteria)
    {
        if (criteria.Sort == SearchSort.Updated || IsBrowse(criteria))
        {
            return query
                .OrderByDescending(d => d.UpdatedOnUtc)
                .ThenBy(d => d.EntityType)
                .ThenBy(d => d.EntityId);
        }

        var qNorm = criteria.NormalizedQuery!;
        return query
            .OrderByDescending(ExactCode(qNorm))
            .ThenByDescending(TitleContainsAll(criteria.Tokens))
            .ThenByDescending(d => SrmDbContext.WordSimilarity(qNorm, d.TitleNorm))
            .ThenByDescending(d => d.UpdatedOnUtc)
            .ThenBy(d => d.EntityType)
            .ThenBy(d => d.EntityId);
    }

    /// <summary>Projects each document's row columns with its rank components (the same expressions
    /// <see cref="Ordered"/> sorts on). Quick orders by these members, so each component is computed once and the
    /// groups can be ordered by their best hit without recomputing anything in C#.</summary>
    private static IQueryable<RankedRow> Ranked(IQueryable<SearchDocument> query, SearchCriteria criteria)
    {
        var d = Expression.Parameter(typeof(SearchDocument), "d");
        var bindings = new List<MemberBinding>
        {
            Expression.Bind(typeof(RankedRow).GetProperty(nameof(RankedRow.Row))!, Rebind(RowColumns, d)),
        };

        if (!IsBrowse(criteria))
        {
            var qNorm = criteria.NormalizedQuery!;
            Expression<Func<SearchDocument, double>> similarity =
                x => SrmDbContext.WordSimilarity(qNorm, x.TitleNorm);
            bindings.Add(Expression.Bind(
                typeof(RankedRow).GetProperty(nameof(RankedRow.ExactCode))!, Rebind(ExactCode(qNorm), d)));
            bindings.Add(Expression.Bind(
                typeof(RankedRow).GetProperty(nameof(RankedRow.TitleContainsAll))!,
                Rebind(TitleContainsAll(criteria.Tokens), d)));
            bindings.Add(Expression.Bind(
                typeof(RankedRow).GetProperty(nameof(RankedRow.Similarity))!, Rebind(similarity, d)));
        }

        return query.Select(Expression.Lambda<Func<SearchDocument, RankedRow>>(
            Expression.MemberInit(Expression.New(typeof(RankedRow)), bindings), d));
    }

    /// <summary>Quick's order: relevance always (browse falls back to the updated order), by the projected
    /// members.</summary>
    private static IOrderedQueryable<RankedRow> OrderedRanked(IQueryable<RankedRow> query, bool browse)
    {
        var ordered = browse
            ? query.OrderByDescending(r => r.Row.UpdatedOnUtc)
            : query
                .OrderByDescending(r => r.ExactCode)
                .ThenByDescending(r => r.TitleContainsAll)
                .ThenByDescending(r => r.Similarity)
                .ThenByDescending(r => r.Row.UpdatedOnUtc);
        return ordered.ThenBy(r => r.Row.EntityType).ThenBy(r => r.Row.EntityId);
    }

    // ── Predicates ──

    private static Expression<Func<SearchDocument, bool>> ExactCode(string qNorm) =>
        d => d.Code != null && d.Code.ToLower() == qNorm;

    private static Expression<Func<SearchDocument, bool>> TitleContainsAll(IReadOnlyList<SearchToken> tokens)
    {
        var d = Expression.Parameter(typeof(SearchDocument), "d");
        Expression body = Expression.Constant(true);
        foreach (var token in tokens)
        {
            body = Expression.AndAlso(body, Rebind(TokenMatch(token, titleOnly: true), d));
        }

        return Expression.Lambda<Func<SearchDocument, bool>>(body, d);
    }

    /// <summary>One token's predicate on <c>TextNorm</c> (matching) or <c>TitleNorm</c> (rank 2). The patterns are
    /// captured variables, so they reach SQL as parameters.</summary>
    private static Expression<Func<SearchDocument, bool>> TokenMatch(SearchToken token, bool titleOnly)
    {
        var escaped = token.Text.EscapeLikePattern();
        if (!token.IsShort)
        {
            var contains = "%" + escaped + "%";
            return titleOnly
                ? d => EF.Functions.Like(d.TitleNorm, contains, LikeEscape)
                : d => EF.Functions.Like(d.TextNorm, contains, LikeEscape);
        }

        var atStart = escaped + "%";
        var afterSpace = "% " + escaped + "%";
        var afterDash = "%-" + escaped + "%";
        return titleOnly
            ? d => EF.Functions.Like(d.TitleNorm, atStart, LikeEscape)
                || EF.Functions.Like(d.TitleNorm, afterSpace, LikeEscape)
                || EF.Functions.Like(d.TitleNorm, afterDash, LikeEscape)
            : d => EF.Functions.Like(d.TextNorm, atStart, LikeEscape)
                || EF.Functions.Like(d.TextNorm, afterSpace, LikeEscape)
                || EF.Functions.Like(d.TextNorm, afterDash, LikeEscape);
    }

    private static Expression Rebind(LambdaExpression lambda, ParameterExpression parameter) =>
        new ParameterReplacer(lambda.Parameters[0], parameter).Visit(lambda.Body);

    /// <summary>Only the columns a <see cref="SearchRow"/> carries: no norms, no filter-only columns or arrays.</summary>
    private static readonly Expression<Func<SearchDocument, DocumentRow>> RowColumns = d => new DocumentRow
    {
        EntityType = d.EntityType,
        EntityId = d.EntityId,
        Title = d.Title,
        Code = d.Code,
        Body = d.Body,
        Status = d.Status,
        ResponsibleUserId = d.ResponsibleUserId,
        PartnerId = d.PartnerId,
        CampaignId = d.CampaignId,
        ProjectId = d.ProjectId,
        ContactId = d.ContactId,
        TaskId = d.TaskId,
        UpdatedOnUtc = d.UpdatedOnUtc,
    };

    private static SearchRow ToRow(DocumentRow d) => new(
        SrmModule.FromName(d.EntityType),
        d.EntityId,
        d.Title,
        d.Code,
        d.Body,
        d.Status,
        d.ResponsibleUserId,
        d.PartnerId,
        d.CampaignId,
        d.ProjectId,
        d.ContactId,
        d.TaskId,
        d.UpdatedOnUtc);

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }

    /// <summary>The materialised <see cref="SearchRow"/> columns, before the type name becomes a
    /// <see cref="SrmModule"/>.</summary>
    private sealed class DocumentRow
    {
        public string EntityType { get; init; } = null!;
        public Guid EntityId { get; init; }
        public string Title { get; init; } = null!;
        public string? Code { get; init; }
        public string? Body { get; init; }
        public string? Status { get; init; }
        public Guid? ResponsibleUserId { get; init; }
        public Guid? PartnerId { get; init; }
        public Guid? CampaignId { get; init; }
        public Guid? ProjectId { get; init; }
        public Guid? ContactId { get; init; }
        public Guid? TaskId { get; init; }
        public DateTimeOffset UpdatedOnUtc { get; init; }
    }

    /// <summary>A row with its relevance components (false/zero in browse mode).</summary>
    private sealed class RankedRow
    {
        public DocumentRow Row { get; init; } = null!;
        public bool ExactCode { get; init; }
        public bool TitleContainsAll { get; init; }
        public double Similarity { get; init; }
    }

    /// <summary>The same orders as <see cref="OrderedRanked"/>, in C#, to rank quick groups by their best hit. Ids
    /// compare by their canonical text, which is Postgres' <c>uuid</c> order.</summary>
    private sealed class RankComparer(bool relevance) : IComparer<RankedRow>
    {
        public static readonly RankComparer Relevance = new(true);
        public static readonly RankComparer Updated = new(false);

        public int Compare(RankedRow? x, RankedRow? y)
        {
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);

            var result = 0;
            if (relevance)
            {
                result = y.ExactCode.CompareTo(x.ExactCode);
                result = result != 0 ? result : y.TitleContainsAll.CompareTo(x.TitleContainsAll);
                result = result != 0 ? result : y.Similarity.CompareTo(x.Similarity);
            }

            result = result != 0 ? result : y.Row.UpdatedOnUtc.CompareTo(x.Row.UpdatedOnUtc);

            // SQL sorts "EntityType" by the database collation (not SrmModule.Value). The seven type names are
            // distinct PascalCase ASCII words, for which ordinal and collation order agree.
            result = result != 0 ? result : string.CompareOrdinal(x.Row.EntityType, y.Row.EntityType);
            return result != 0
                ? result
                : string.CompareOrdinal(x.Row.EntityId.ToString(), y.Row.EntityId.ToString());
        }
    }
}
