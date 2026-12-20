using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The smallest aggregate in the module, and most of what it guarantees is what it refuses: no note without a
/// body, none without an author, none about nothing, none about two things at once — and no way at all to
/// change one afterwards.
/// </summary>
public class NoteTests
{
    private static readonly Guid Author = Guid.NewGuid();

    /// <summary>A note must name exactly one owner, so a test that is not *about* the owner still has to supply
    /// one. A partner is the cheapest to state — it is the root of the chain the others hang from.</summary>
    private static Guid Owner => Guid.NewGuid();

    [Fact]
    public void Create_KeepsTheBodyAndTheAuthor()
    {
        var note = Note.Create("The kickoff went well; weekly delivery agreed.", Author, partnerId: Owner);

        Assert.Equal("The kickoff went well; weekly delivery agreed.", note.Body);
        Assert.Equal(Author, note.AuthorUserId);
        Assert.NotEqual(Guid.Empty, note.Id);
    }

    [Fact]
    public void Create_TrimsTheBody()
    {
        var note = Note.Create("   padded   ", Author, partnerId: Owner);

        Assert.Equal("padded", note.Body);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RefusesABlankBody(string body)
    {
        Assert.ThrowsAny<ArgumentException>(() => Note.Create(body, Author, partnerId: Owner));
    }

    [Fact]
    public void Create_RefusesABodyLongerThanTheBound()
    {
        var tooLong = new string('a', Note.MaxBodyLength + 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => Note.Create(tooLong, Author, partnerId: Owner));
    }

    /// <summary>The bound itself is legal — the guard rejects what is past it, not what reaches it.</summary>
    [Fact]
    public void Create_AcceptsABodyExactlyAtTheBound()
    {
        var note = Note.Create(new string('a', Note.MaxBodyLength), Author, partnerId: Owner);

        Assert.Equal(Note.MaxBodyLength, note.Body.Length);
    }

    [Fact]
    public void Create_RefusesAnEmptyAuthor()
    {
        Assert.Throws<ArgumentException>(() =>
            Note.Create("Something happened.", Guid.Empty, partnerId: Owner));
    }

    // ── The owner reference ───────────────────────────────────────────────────

    [Fact]
    public void Create_AcceptsASingleOwner()
    {
        var contactId = Guid.NewGuid();

        var note = Note.Create("Called; no answer.", Author, contactId: contactId);

        Assert.Equal(contactId, note.ContactId);
        Assert.Null(note.PartnerId);
        Assert.Null(note.CampaignId);
        Assert.Null(note.ProjectId);
        Assert.Null(note.TaskId);
    }

    /// <summary>A task is an owner on the same terms as the other four, not in addition to them.</summary>
    [Fact]
    public void Create_AcceptsATaskAsItsOwner()
    {
        var taskId = Guid.NewGuid();

        var note = Note.Create("Moved the deadline; field team travelling.", Author, taskId: taskId);

        Assert.Equal(taskId, note.TaskId);
        Assert.Null(note.PartnerId);
        Assert.Null(note.CampaignId);
        Assert.Null(note.ProjectId);
        Assert.Null(note.ContactId);
    }

    /// <summary>Zero owners is refused. A note is only ever read from its owner's screen, so one that names
    /// nothing is reachable from nowhere — storing it would be indistinguishable from losing it.</summary>
    [Fact]
    public void Create_RefusesNoOwnerAtAll()
    {
        var exception = Assert.Throws<BusinessRuleViolationException>(() =>
            Note.Create("General observation.", Author));

        // Nothing was supplied, so the message names what was expected instead.
        Assert.Contains("exactly one owner", exception.Message);
    }

    [Fact]
    public void Create_RefusesTwoOwners()
    {
        var exception = Assert.Throws<BusinessRuleViolationException>(() =>
            Note.Create("Ambiguous.", Author, partnerId: Guid.NewGuid(), campaignId: Guid.NewGuid()));

        // The message names the offending pair, so a caller can see which two it supplied.
        Assert.Contains("PartnerId", exception.Message);
        Assert.Contains("CampaignId", exception.Message);
    }

    /// <summary>
    /// A task alongside any other owner is the same violation. Asserted for each of the four rather than for
    /// one of them: the guard is a list of five independent branches, and a theory over all four is what
    /// catches a fifth branch being added to the property but forgotten in the guard.
    /// </summary>
    [Theory]
    [InlineData("PartnerId")]
    [InlineData("CampaignId")]
    [InlineData("ProjectId")]
    [InlineData("ContactId")]
    public void Create_RefusesATaskAlongsideAnotherOwner(string other)
    {
        var otherId = Guid.NewGuid();

        var exception = Assert.Throws<BusinessRuleViolationException>(() => Note.Create(
            "Ambiguous.", Author,
            partnerId: other == "PartnerId" ? otherId : null,
            campaignId: other == "CampaignId" ? otherId : null,
            projectId: other == "ProjectId" ? otherId : null,
            contactId: other == "ContactId" ? otherId : null,
            taskId: Guid.NewGuid()));

        Assert.Contains(other, exception.Message);
        Assert.Contains("TaskId", exception.Message);
    }

    /// <summary>An empty id is not a reference, so a payload carrying only empty ids names no owner at
    /// all.</summary>
    [Fact]
    public void Create_RefusesAPayloadOfOnlyEmptyIds()
    {
        Assert.Throws<BusinessRuleViolationException>(() =>
            Note.Create("Nothing named.", Author, partnerId: Guid.Empty, taskId: Guid.Empty));
    }

    /// <summary>An empty id is not a reference. Supplying one alongside a real owner is a single owner, not
    /// two — and it is stored as absent rather than as a zero Guid that would then fail its foreign key.</summary>
    [Fact]
    public void Create_TreatsAnEmptyIdAsAbsent()
    {
        var partnerId = Guid.NewGuid();

        var note = Note.Create("Fine.", Author, partnerId: partnerId, projectId: Guid.Empty, taskId: Guid.Empty);

        Assert.Equal(partnerId, note.PartnerId);
        Assert.Null(note.ProjectId);
        Assert.Null(note.TaskId);
    }

    // ── What is deliberately absent ───────────────────────────────────────────

    /// <summary>A note is born live. Retraction is a soft delete performed through the repository, and nothing
    /// in the domain can produce a note that is already retracted.</summary>
    [Fact]
    public void Create_ProducesALiveNote()
    {
        var note = Note.Create("Fresh.", Author, partnerId: Owner);

        Assert.False(note.IsDeleted);
        Assert.Null(note.DeletedOnUtc);
        Assert.Null(note.DeletedBy);
    }

    /// <summary>The two facts about the observation, carried as given.</summary>
    [Fact]
    public void Create_KeepsTheIncidentAndFollowUpFlags()
    {
        var note = Note.Create(
            "Delivery van turned away at the border.", Author, partnerId: Owner,
            isIncident: true, followUpRequired: true);

        Assert.True(note.IsIncident);
        Assert.True(note.FollowUpRequired);
    }

    /// <summary>Both default to false, so every note written before they existed reads as what it was: not an
    /// incident, and calling for nothing.</summary>
    [Fact]
    public void Create_DefaultsBothFlagsToFalse()
    {
        var note = Note.Create("Routine check-in.", Author, partnerId: Owner);

        Assert.False(note.IsIncident);
        Assert.False(note.FollowUpRequired);
    }

    /// <summary>They are independent: an incident need not be followed up, and a follow-up need not be about
    /// anything having gone wrong.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Create_CarriesEitherFlagWithoutTheOther(bool isIncident, bool followUpRequired)
    {
        var note = Note.Create(
            "Observed.", Author, partnerId: Owner,
            isIncident: isIncident, followUpRequired: followUpRequired);

        Assert.Equal(isIncident, note.IsIncident);
        Assert.Equal(followUpRequired, note.FollowUpRequired);
    }

    /// <summary>
    /// Append-only, enforced by the absence of a surface rather than by a guard: there is no <c>Update</c>, no
    /// setter and no method that mutates the text. This asserts the absence so that adding one is a deliberate
    /// act that breaks a test rather than a quiet drift.
    /// <para>
    /// It covers the two flags for free — they are properties with private setters, so the property sweep below
    /// is what stops either becoming flippable after the fact.
    /// </para>
    /// </summary>
    [Fact]
    public void ANote_HasNoWayToChangeWhatItSays()
    {
        var mutators = typeof(Note)
            .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
            // IsSpecialName drops the property getters, which are methods too — what is under test is whether
            // anything can be *called* to change the note.
            .Where(m => m.DeclaringType == typeof(Note) && !m.IsSpecialName)
            .Select(m => m.Name)
            .ToList();

        Assert.Empty(mutators);
        Assert.All(
            typeof(Note).GetProperties(),
            p => Assert.False(p.SetMethod?.IsPublic ?? false, $"{p.Name} has a public setter."));
    }
}
