using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Notes.Aggregates;

/// <summary>
/// Something someone observed, written down against a partner, a campaign, a project, a contact or a task —
/// against exactly one of them. The sixth SRM aggregate and the smallest: a body, an author, and one owner.
/// <para>
/// <strong>Append-only.</strong> There is no <c>Update</c> method, and the absence is the rule rather than an
/// omission: correcting a note means retracting it and writing another, so a reader can trust that what a note
/// says is what was said. <c>PurchaseOrderNote</c> in the codebase this grew from states the same rule in the
/// same place.
/// </para>
/// <para>
/// <strong>A note carries no judgement that feeds a computed score.</strong> No rating and no category — those
/// belong to <see cref="PartnerAssessmentRatings.Aggregates.PartnerAssessmentRating"/>, which is its own
/// aggregate for that reason. The legacy schema conflated the two into one table and paid for it with a score
/// column computed five different ways; nothing here feeds a partner's rating.
/// </para>
/// <para>
/// That sentence used to read "no rating, no category, <em>no incident flag</em>", and the incident half is
/// <strong>deliberately reversed</strong> rather than quietly dropped. The rule it stood for is the one above,
/// narrowed to what it was actually protecting: the legacy's damage came from fields feeding a number, and
/// <see cref="IsIncident"/> feeds nothing. It says what kind of observation this is — something went wrong —
/// not what the record it hangs off is worth. The counter-argument is worth keeping: somebody decided the
/// observation was an incident, so it is a judgement of a kind. The narrowed rule is why it is accepted anyway,
/// and it is the test any future field must pass: <em>does it feed a number?</em>
/// </para>
/// <para>
/// The first <see cref="SoftDeletableEntity"/> in SRM. Retraction marks the row deleted rather than removing
/// it: the record survives while leaving every read, because the global query filter excludes it.
/// </para>
/// </summary>
public sealed class Note : SoftDeletableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Body"/> column; the create validator refuses a longer body so it never
    /// reaches the database. The same width <c>TaskItem.MaxDescriptionLength</c> uses, because it is the same
    /// kind of value — free prose a user types — not by coincidence.</summary>
    public const int MaxBodyLength = 2000;

    /// <summary>How many documents one note may carry. The create validator refuses more before the guard here
    /// is reached.</summary>
    public const int MaxDocuments = 10;

    private readonly List<NoteTag> _tags = new();
    private readonly List<NoteDocument> _documents = new();

    private Note()
    {
    }

    private Note(string body, Guid authorUserId)
    {
        Id = Guid.NewGuid();
        Body = body;
        AuthorUserId = authorUserId;
    }

    /// <summary>What was observed. Required — a note with no text is not a record of anything.</summary>
    public string Body { get; private set; } = string.Empty;

    /// <summary>
    /// Who wrote it. Required. A bare local user id: it names a user in the Identity service, so it carries no
    /// foreign key and is checked through <c>IUserDirectory</c> before it is stored.
    /// <para>
    /// Deliberately <em>not</em> read off the audit <c>CreatedBy</c> column, which the interceptor stamps.
    /// Three reasons, and any one of them is sufficient: that column is a <c>string?</c>, so a domain invariant
    /// would rest on a value this class never writes; it is null for anything a background job saves, and an
    /// unauthored note is nonsense; and the retraction rule reads the author, so leaving it in audit would put
    /// a business rule on forensic data. The assignee on a task is split from <c>CreatedBy</c> for a weaker
    /// version of the same reason.
    /// </para>
    /// </summary>
    public Guid AuthorUserId { get; private set; }

    // ── Two facts about the observation, set at creation and never revised ───────
    // Both are properties of what was seen rather than judgements of what it was seen about, which is the line
    // the class documentation above draws. Neither has a setter: this aggregate has no Update, so a flag that
    // could be flipped afterwards would be the first mutable thing on it and would quietly make the record
    // something other than what was written.

    /// <summary>Whether the note describes something that went wrong. Defaults to false. Gates nothing — it is
    /// stored and returned, and no read narrows on it.</summary>
    public bool IsIncident { get; private set; }

    /// <summary>
    /// Whether writing this note called for someone to follow it up. Defaults to false.
    /// <para>
    /// Stored rather than derived from whether a task names this note as its source, and the distinction
    /// matters: this is a record of what was decided when the note was written, so deriving it would make a
    /// historical assertion depend on another aggregate's present state — and would silently rewrite what the
    /// note said if that task were ever removed. True here with no task to show for it is therefore a
    /// meaningful state, not an inconsistency.
    /// </para>
    /// </summary>
    public bool FollowUpRequired { get; private set; }

    // ── The owner reference: exactly one of the five ─────────────────────────────
    // Not five independent links, and not the legacy's denormalised set. A note is written about one thing, and
    // the schema already holds the rest of the chain (Project → Campaign, Project → Partner, Contact →
    // Partner), so naming a project already names its campaign and its partner.
    //
    // Zero is refused. A note is only ever read from its owner's detail screen — there is no list of notes
    // belonging to nothing, and no plan for one — so an unowned note would be written once and reachable from
    // nowhere afterwards. Storing it would be indistinguishable from losing it. The legacy schema allowed the
    // orphan and the product never grew a place to show it.
    //
    // A task is an owner on the same terms: TaskItem carries these same four references, and it too must name
    // exactly one, so naming a task transitively names a partner, a campaign, a project or a contact. The note
    // still stores its own reference rather than resolving one through the task — what the note is *about* is
    // the task, and flattening that into the task's owner would lose the distinction on every read.
    public Guid? PartnerId { get; private set; }
    public Guid? CampaignId { get; private set; }
    public Guid? ProjectId { get; private set; }
    public Guid? ContactId { get; private set; }
    public Guid? TaskId { get; private set; }

    // ── Tags: written with the note, never revised ───────────────────────────────
    // The same rule as the two flags above. There is no SetTags: re-tagging a note means retracting it and
    // writing another, exactly as correcting its body does. The navigation is what the list filter and the
    // list's Include read; the id projection is what the mapper reads.
    //
    // Retraction leaves the links in place. A retracted note is a record that survives, invisible, and its tags
    // are part of that record; the mapping keeps EF from cascading a soft delete into a hard one.
    public IReadOnlyCollection<NoteTag> Tags => _tags;
    public IReadOnlyCollection<Guid> TagIds => _tags.Select(t => t.TagId).ToList();

    // ── Documents: attached with the note, never revised ─────────────────────────
    // Same rule as tags: no SetDocuments. Order is the order the caller sent, kept in Position. Retraction
    // leaves the links in place, for the same reason it leaves the tag links.
    public IReadOnlyCollection<NoteDocument> Documents => _documents;
    public IReadOnlyCollection<Guid> DocumentIds =>
        _documents.OrderBy(d => d.Position).Select(d => d.DocumentId).ToList();

    /// <summary>
    /// Creates a note from everything it will ever have — body, owner, flags, tags and up to
    /// <see cref="MaxDocuments"/> attached documents. There is no second step and no setter — the aggregate
    /// is complete the moment it exists, and stays that way.
    /// <para>
    /// No <c>nowUtc</c> parameter and no domain event: a note has no lifecycle to announce. Adding an event
    /// here without an <c>INotificationHandler</c> would fail the Mediator generator (MSG0005), and there is
    /// nothing for such a handler to do.
    /// </para>
    /// </summary>
    public static Note Create(
        string body,
        Guid authorUserId,
        Guid? partnerId = null,
        Guid? campaignId = null,
        Guid? projectId = null,
        Guid? contactId = null,
        Guid? taskId = null,
        bool isIncident = false,
        bool followUpRequired = false,
        IEnumerable<Guid>? tagIds = null,
        IEnumerable<Guid>? documentIds = null)
    {
        Guard.Against.NullOrWhiteSpace(body);
        Guard.Against.OutOfRange(body.Trim().Length, nameof(body), 1, MaxBodyLength);
        Guard.Against.Default(authorUserId);
        RequireExactlyOneOwner(partnerId, campaignId, projectId, contactId, taskId);

        var note = new Note(body.Trim(), authorUserId)
        {
            IsIncident = isIncident,
            FollowUpRequired = followUpRequired,
            PartnerId = Empty(partnerId),
            CampaignId = Empty(campaignId),
            ProjectId = Empty(projectId),
            ContactId = Empty(contactId),
            TaskId = Empty(taskId),
        };

        // Normalized by the shared core: duplicates collapse, empty ids drop. Whether each id exists, and whether a
        // retired one may be assigned, is the handler's check.
        TagLinks.Replace(note._tags, tagIds, id => new NoteTag(id));

        // Same normalisation as tags (duplicates collapse keeping the first occurrence, empty ids drop), then the
        // cap. Whether each id exists is the handler's check; a document filed against any record is accepted.
        var documents = TagLinks.Normalize(documentIds);
        Guard.Against.OutOfRange(documents.Count, nameof(documentIds), 0, MaxDocuments);
        for (var position = 0; position < documents.Count; position++)
        {
            note._documents.Add(new NoteDocument(documents[position], position));
        }

        return note;
    }

    /// <summary>
    /// A note is written about exactly one thing — one of five candidates. Neither zero nor two.
    /// <para>
    /// One guard rather than two, because the two failures are the same mistake: the caller has named the
    /// subject of the note wrongly. Splitting it into an at-least-one and an at-most-one check would report
    /// them as unrelated problems and make a caller fix them one at a time. The message names what was
    /// supplied, so which half was violated is readable from it.
    /// </para>
    /// <para>
    /// Enforced here rather than by a database check constraint: neither this codebase nor the one it grew from
    /// uses <c>HasCheckConstraint</c> anywhere, and inventing the mechanism for one rule would put the
    /// invariant somewhere nobody looks for invariants. <c>TaskItem</c> carries the same guard for the same
    /// reason.
    /// </para>
    /// </summary>
    private static void RequireExactlyOneOwner(
        Guid? partnerId, Guid? campaignId, Guid? projectId, Guid? contactId, Guid? taskId)
    {
        var named = new List<string>(5);
        if (Empty(partnerId) is not null)
        {
            named.Add(nameof(PartnerId));
        }

        if (Empty(campaignId) is not null)
        {
            named.Add(nameof(CampaignId));
        }

        if (Empty(projectId) is not null)
        {
            named.Add(nameof(ProjectId));
        }

        if (Empty(contactId) is not null)
        {
            named.Add(nameof(ContactId));
        }

        if (Empty(taskId) is not null)
        {
            named.Add(nameof(TaskId));
        }

        if (named.Count == 0)
        {
            throw new BusinessRuleViolationException(
                "A note must reference exactly one owner, but none of PartnerId, CampaignId, ProjectId, " +
                "ContactId or TaskId was supplied.");
        }

        if (named.Count > 1)
        {
            throw new BusinessRuleViolationException(
                $"A note must reference exactly one owner, but {string.Join(" and ", named)} were supplied.");
        }
    }

    /// <summary>An empty id is not a reference — treat it as absent rather than storing a zero Guid that would
    /// then fail its foreign key.</summary>
    private static Guid? Empty(Guid? id) => id is { } value && value != Guid.Empty ? value : null;
}
