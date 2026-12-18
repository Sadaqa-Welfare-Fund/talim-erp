namespace Talim.Erp.Srm.Infrastructure.Persistence;

/// <summary>Infra projection row backing global search. Not a domain aggregate — written only by SQL (never
/// <c>DbSet.Add</c>); mapped so migrations and read queries stay EF-native. Ids only, never labels.</summary>
public sealed class SearchDocument
{
    public string EntityType { get; set; } = null!;
    public Guid EntityId { get; set; }
    public string Title { get; set; } = null!;
    public string? Code { get; set; }
    public string? Body { get; set; }
    public string? Status { get; set; }
    public Guid? TypeId { get; set; }
    public string? Priority { get; set; }
    public bool? IsPaused { get; set; }
    public bool? IsBlocked { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public Guid? ResponsibleUserId { get; set; }
    public List<Guid> CountryIds { get; set; } = [];
    public List<Guid> TagIds { get; set; } = [];
    public Guid? PartnerId { get; set; }
    public Guid? CampaignId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? ContactId { get; set; }
    public Guid? TaskId { get; set; }
    public DateTimeOffset CreatedOnUtc { get; set; }
    public DateTimeOffset UpdatedOnUtc { get; set; }

    /// <summary>Stored generated column: <c>srm_search_normalize("Title")</c>.</summary>
    public string TitleNorm { get; private set; } = null!;

    /// <summary>Stored generated column: normalised code + title + body.</summary>
    public string TextNorm { get; private set; } = null!;
}
