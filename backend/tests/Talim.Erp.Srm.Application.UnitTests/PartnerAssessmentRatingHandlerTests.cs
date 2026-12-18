using Ardalis.Result;
using Ardalis.Specification;
using Microsoft.Extensions.Logging.Abstractions;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.CreatePartnerAssessmentRating;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.RetractPartnerAssessmentRating;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.ListPartnerAssessmentRatings;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The rating write side: every reference is verified before the judgement is recorded, each failure naming its
/// own field — and a retraction is refused unless the caller gave the rating.
/// <para>
/// <see cref="_raterId"/> stands for the caller the request pipeline resolved, not for anything a client sent:
/// the endpoint fills the command's author from <c>ICurrentUserContext.LocalUserId</c>. That is what lets the
/// retraction cases hand the same id to both sides and have the comparison mean something.
/// </para>
/// </summary>
public class PartnerAssessmentRatingHandlerTests
{
    private readonly Mock<IPartnerAssessmentRatingRepository> _repository = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<IAssessmentCriterionRepository> _criteria = new();
    private readonly Mock<IUserDirectory> _users = new();
    private readonly Mock<IPartnerAssessmentRatingReferenceNameResolver> _names = new();

    private static readonly DateTimeOffset Now = new(2026, 8, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _raterId = Guid.NewGuid();
    private readonly Partner _partner = PartnerTestData.ValidPartner();
    private readonly AssessmentCriterion _criterion =
        AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Communication");

    /// <summary>Every criterion the catalogue is standing in for, keyed by id. <see cref="Known"/> puts one
    /// here; <c>ListByIdsAsync</c> answers out of it, so an id absent from the dictionary reads back as "no
    /// such criterion" exactly as the unfiltered repository lookup would.</summary>
    private readonly Dictionary<Guid, AssessmentCriterion> _catalogue = [];

    public PartnerAssessmentRatingHandlerTests()
    {
        // The happy path by default; each test spoils exactly the reference it is about.
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(_partner);
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        Known(_criterion);

        // Stubbed the way the real repository behaves: unfiltered by IsActive and partner type, returning only
        // the rows that exist. That is what keeps "no such criterion", "retired" and "wrong type" three
        // distinguishable refusals rather than one absence.
        _criteria.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                ids.Where(_catalogue.ContainsKey).Select(id => _catalogue[id]).ToList());

        // The resolver is stubbed to name nothing, so NameFor falls back to the id — which is the documented
        // degradation and keeps these tests about the handlers rather than about resolution.
        _names.Setup(r => r.ResolveAsync(
                It.IsAny<PartnerAssessmentRating>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerAssessmentRatingReferenceNames.Empty);
        _names.Setup(r => r.ResolveForListAsync(
                It.IsAny<IEnumerable<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerAssessmentRatingReferenceNames.Empty);
    }

    private AssessmentCriterion Known(AssessmentCriterion criterion)
    {
        _catalogue[criterion.Id] = criterion;
        return criterion;
    }

    private CreatePartnerAssessmentRatingCommandHandler CreateHandler() =>
        new(_repository.Object, _partners.Object, _criteria.Object, _users.Object,
            _names.Object, TimeProvider.System);

    private static CreatePartnerAssessmentRatingItem Item(
        Guid criterionId, int score = 5, string? comment = null) => new(criterionId, score, comment);

    /// <summary>The single-rating case, which is a batch of one.</summary>
    private CreatePartnerAssessmentRatingCommand Command(int score = 5, string? comment = null) =>
        Batch(Item(_criterion.Id, score, comment));

    private CreatePartnerAssessmentRatingCommand Batch(params CreatePartnerAssessmentRatingItem[] items) =>
        new(_partner.Id, items, _raterId);

    /// <summary>Captures what the handler staged. Both members are hooked: the batch stages through
    /// <c>AddRangeAsync</c>, and the single-add overload stays covered so a regression to a per-entry loop is
    /// still visible here rather than silently uncounted.</summary>
    private List<PartnerAssessmentRating> CaptureAdded()
    {
        var added = new List<PartnerAssessmentRating>();
        _repository
            .Setup(r => r.AddAsync(It.IsAny<PartnerAssessmentRating>(), It.IsAny<CancellationToken>()))
            .Callback((PartnerAssessmentRating r, CancellationToken _) => added.Add(r))
            .ReturnsAsync((PartnerAssessmentRating r, CancellationToken _) => r);
        _repository
            .Setup(r => r.AddRangeAsync(
                It.IsAny<IEnumerable<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<PartnerAssessmentRating> r, CancellationToken _) => added.AddRange(r))
            .ReturnsAsync((IEnumerable<PartnerAssessmentRating> r, CancellationToken _) => r.ToList());
        return added;
    }

    // ── Recording ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_RecordsWithTheResolvedAuthor()
    {
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(Command(score: 4), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var rating = Assert.Single(added);
        Assert.Equal(_partner.Id, rating.PartnerId);
        Assert.Equal(_criterion.Id, rating.AssessmentCriterionId);
        Assert.Equal(4, rating.Score);
        Assert.Equal(_raterId, rating.RatedByUserId);

        var dto = Assert.Single(result.Value);
        Assert.Equal(_raterId, dto.RatedBy.Id);
        Assert.Equal(_criterion.Id.ToString(), dto.Criterion.Id);
    }

    [Fact]
    public async Task Create_DeactivatedAuthor_ReturnsInvalid()
    {
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "RatedByUserId");
        Assert.Empty(added);
    }

    /// <summary>The partner is the resource the route addresses, so its absence is a 404 rather than a field
    /// the caller retypes.</summary>
    [Fact]
    public async Task Create_UnknownPartner_ReturnsNotFound()
    {
        _partners.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((Partner?)null);
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Empty(added);
    }

    [Fact]
    public async Task Create_UnknownCriterion_ReturnsInvalid()
    {
        var added = CaptureAdded();

        // Never registered with Known(), so the catalogue does not hold it.
        var result = await CreateHandler().Handle(Batch(Item(Guid.NewGuid())), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Ratings[0].AssessmentCriterionId");
        Assert.Empty(added);
    }

    /// <summary>The check that keeps a per-criterion average meaningful: an NGO scored on another type's
    /// criterion would group ratings under something that does not apply to it.</summary>
    [Fact]
    public async Task Create_CriterionOfAnotherPartnerType_ReturnsInvalid()
    {
        var foreign = Known(AssessmentCriterion.Create(Guid.NewGuid(), "Accountability"));
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(Batch(Item(foreign.Id)), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Ratings[0].AssessmentCriterionId");
        Assert.Empty(added);
    }

    [Fact]
    public async Task Create_RetiredCriterion_ReturnsInvalid()
    {
        var retired = AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Communication");
        retired.Update("Communication", isActive: false);
        Known(retired);
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(Batch(Item(retired.Id)), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Ratings[0].AssessmentCriterionId");
        Assert.Empty(added);
    }

    /// <summary>Repeated ratings of the same criterion are the feature, not a conflict — nothing in the handler
    /// looks for an existing one. Across submissions: within one, the validator refuses the repeat.</summary>
    [Fact]
    public async Task Create_SameCriterionInASeparateSubmission_RecordsBoth()
    {
        var added = CaptureAdded();

        await CreateHandler().Handle(Command(score: 2, comment: "three unanswered emails"), CancellationToken.None);
        await CreateHandler().Handle(Command(score: 5), CancellationToken.None);

        Assert.Equal(2, added.Count);
        Assert.Equal([2, 5], added.Select(r => r.Score));
        Assert.All(added, r => Assert.Equal(_criterion.Id, r.AssessmentCriterionId));
    }

    // ── The batch ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_Batch_RecordsEveryEntryInSubmissionOrder()
    {
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));
        var third = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Cost"));
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 4), Item(second.Id, 2, "slipped twice"), Item(third.Id, 5)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, added.Count);
        Assert.Equal([_criterion.Id, second.Id, third.Id], added.Select(r => r.AssessmentCriterionId));
        Assert.Equal([4, 2, 5], added.Select(r => r.Score));

        // The response preserves submission order, so a client can pair each result with the field it sent.
        Guid[] submitted = [_criterion.Id, second.Id, third.Id];
        Assert.Equal(submitted.Select(id => id.ToString()), result.Value.Select(d => d.Criterion.Id));
    }

    /// <summary>Every entry of one submission shares the instant it was submitted at — the handler reads the
    /// clock once, not per entry.</summary>
    [Fact]
    public async Task Create_Batch_StampsOneCreationInstantAcrossTheSubmission()
    {
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));
        var added = CaptureAdded();

        await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 5), Item(second.Id, 4)), CancellationToken.None);

        Assert.Equal(2, added.Count);
        Assert.Single(added.Select(r => r.CreatedOnUtc).Distinct());
    }

    /// <summary>All-or-nothing: the offending entry sits in the middle, and none of its siblings survives it.</summary>
    [Fact]
    public async Task Create_Batch_OneIneligibleEntry_PersistsNothing()
    {
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));
        var retired = AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Cost");
        retired.Update("Cost", isActive: false);
        Known(retired);
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 5), Item(retired.Id, 4), Item(second.Id, 3)),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Ratings[1].AssessmentCriterionId");
        Assert.Empty(added);
    }

    /// <summary>Several bad entries come back together. A form that surfaces one error per round trip is the
    /// thing indexing was added to avoid.</summary>
    [Fact]
    public async Task Create_Batch_ReportsEveryIneligibleEntry()
    {
        var foreign = Known(AssessmentCriterion.Create(Guid.NewGuid(), "Accountability"));
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 5), Item(foreign.Id, 4), Item(Guid.NewGuid(), 3)),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Ratings[1].AssessmentCriterionId");
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Ratings[2].AssessmentCriterionId");
        Assert.DoesNotContain(result.ValidationErrors, e => e.Identifier.StartsWith("Ratings[0]", StringComparison.Ordinal));
        Assert.Empty(added);
    }

    [Fact]
    public async Task Create_Batch_DeactivatedAuthor_PersistsNothing()
    {
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 5), Item(second.Id, 4)), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Empty(added);
    }

    [Fact]
    public async Task Create_Batch_UnknownPartner_ReturnsNotFound()
    {
        _partners.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Partner?)null);
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 5), Item(second.Id, 4)), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Empty(added);
    }

    /// <summary>
    /// The hoist, asserted rather than assumed. A twenty-entry submission must ask three questions, not sixty:
    /// one author check, one partner load, one criterion lookup. Reverting to per-entry calls would keep every
    /// other test in this class green.
    /// </summary>
    [Fact]
    public async Task Create_Batch_AsksEachReferenceQuestionOnce()
    {
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));
        var third = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Cost"));
        CaptureAdded();

        await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 5), Item(second.Id, 4), Item(third.Id, 3)), CancellationToken.None);

        _users.Verify(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        _partners.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        _criteria.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        _names.Verify(
            r => r.ResolveForListAsync(
                It.IsAny<IEnumerable<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// One event per criterion judged, each naming its own criterion — which is what makes the activity log say
    /// "rated Delivery 4/5" rather than "an assessment happened". The name comes off the dictionary the handler
    /// already built to validate the batch, so this asserts the free path stays free: no additional criterion
    /// lookup is made.
    /// </summary>
    [Fact]
    public async Task Create_Batch_RaisesOneRecordedEventPerCriterionNamingIt()
    {
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));
        var third = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Cost"));
        var added = CaptureAdded();

        await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 5), Item(second.Id, 4), Item(third.Id, 3)), CancellationToken.None);

        var recorded = added
            .SelectMany(r => r.DomainEvents.OfType<PartnerAssessmentRatingRecordedDomainEvent>())
            .ToList();

        Assert.Equal(3, recorded.Count);
        Assert.All(recorded, e => Assert.Equal(_partner.Id, e.PartnerId));
        Assert.Equal(
            [(_criterion.Name, 5), (second.Name, 4), (third.Name, 3)],
            recorded.Select(e => (e.CriterionName, e.Score)).ToArray());

        _criteria.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Refusals are collected before anything is created, so a bad entry costs the whole submission its
    /// rows — there is no half-logged assessment.</summary>
    [Fact]
    public async Task Create_RefusedBatch_RaisesNoRecordedEvent()
    {
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));
        var added = CaptureAdded();

        var result = await CreateHandler().Handle(
            Batch(Item(_criterion.Id, 5), Item(second.Id, 4), Item(Guid.NewGuid(), 3)), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Empty(added);
    }

    // ── Retraction ───────────────────────────────────────────────────────────

    private RetractPartnerAssessmentRatingCommandHandler RetractHandler(Guid? actor)
    {
        var currentUser = new CurrentUserContext();
        currentUser.Resolve(actor);
        return new RetractPartnerAssessmentRatingCommandHandler(
            _repository.Object, _criteria.Object, currentUser, TimeProvider.System,
            NullLogger<RetractPartnerAssessmentRatingCommandHandler>.Instance);
    }

    private PartnerAssessmentRating VisibleRating()
    {
        var rating = PartnerAssessmentRating.Create(
            _partner.Id, _criterion.Id, _criterion.Name, 5, null, _raterId, Now);
        _repository.Setup(r => r.GetVisibleByIdAsync(rating.Id, It.IsAny<CancellationToken>())).ReturnsAsync(rating);
        return rating;
    }

    [Fact]
    public async Task Retract_ByAuthor_Succeeds()
    {
        var rating = VisibleRating();

        var result = await RetractHandler(_raterId).Handle(
            new RetractPartnerAssessmentRatingCommand(rating.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _repository.Verify(r => r.DeleteAsync(rating, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>The one lookup this handler makes exists for the record it leaves: the rating holds the
    /// criterion's id and the log wants its name.</summary>
    [Fact]
    public async Task Retract_CarriesTheCriterionNameIntoTheEvent()
    {
        var rating = VisibleRating();

        await RetractHandler(_raterId).Handle(
            new RetractPartnerAssessmentRatingCommand(rating.Id), CancellationToken.None);

        var retracted = Assert.Single(rating.DomainEvents.OfType<PartnerAssessmentRatingRetractedDomainEvent>());

        Assert.Equal(_criterion.Name, retracted.CriterionName);
        Assert.Equal(_criterion.Id, retracted.AssessmentCriterionId);
        Assert.Equal(5, retracted.Score);
    }

    /// <summary>The criterion catalogue offers no delete, so an unresolvable criterion means the data is wrong —
    /// not that the caller did something unusual. Refusing the retraction would trade a cosmetic gap in an audit
    /// line for a user unable to correct a judgement.</summary>
    [Fact]
    public async Task Retract_UnresolvableCriterion_StillSucceedsWithNoName()
    {
        var rating = VisibleRating();
        _catalogue.Remove(_criterion.Id);

        var result = await RetractHandler(_raterId).Handle(
            new RetractPartnerAssessmentRatingCommand(rating.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _repository.Verify(r => r.DeleteAsync(rating, It.IsAny<CancellationToken>()), Times.Once);

        var retracted = Assert.Single(rating.DomainEvents.OfType<PartnerAssessmentRatingRetractedDomainEvent>());
        Assert.Null(retracted.CriterionName);
    }

    [Fact]
    public async Task Retract_BySomebodyElse_ReturnsForbidden()
    {
        var rating = VisibleRating();

        var result = await RetractHandler(Guid.NewGuid()).Handle(
            new RetractPartnerAssessmentRatingCommand(rating.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        _repository.Verify(
            r => r.DeleteAsync(It.IsAny<PartnerAssessmentRating>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>An unresolved actor is nobody, and nobody is not the author — refused, not an error.</summary>
    [Fact]
    public async Task Retract_UnresolvedActor_ReturnsForbidden()
    {
        var rating = VisibleRating();

        var result = await RetractHandler(actor: null).Handle(
            new RetractPartnerAssessmentRatingCommand(rating.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    /// <summary>Unknown and already-retracted are the same answer, because the visible lookup cannot tell them
    /// apart — a retracted rating does not exist as far as any read is concerned.</summary>
    [Fact]
    public async Task Retract_UnknownOrAlreadyRetracted_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetVisibleByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAssessmentRating?)null);

        var result = await RetractHandler(_raterId).Handle(
            new RetractPartnerAssessmentRatingCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    // ── Listing ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_UnknownPartner_ReturnsNotFound()
    {
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await new ListPartnerAssessmentRatingsQueryHandler(
                _repository.Object, _partners.Object, _names.Object)
            .Handle(new ListPartnerAssessmentRatingsQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    /// <summary>An empty page for an existing partner means "no ratings", which is why the partner is checked
    /// separately rather than inferred from an empty result.</summary>
    [Fact]
    public async Task List_PartnerWithNoRatings_ReturnsEmptyPage()
    {
        _repository.Setup(r => r.ListAsync(
                It.IsAny<ISpecification<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _repository.Setup(r => r.CountAsync(
                It.IsAny<ISpecification<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        var result = await new ListPartnerAssessmentRatingsQueryHandler(
                _repository.Object, _partners.Object, _names.Object)
            .Handle(new ListPartnerAssessmentRatingsQuery(_partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
    }

    [Fact]
    public async Task List_ReturnsThePageAndTheFilteredTotal()
    {
        var ratings = new List<PartnerAssessmentRating>
        {
            PartnerAssessmentRating.Create(_partner.Id, _criterion.Id, "Financial Controls", 5, null, _raterId, Now),
            PartnerAssessmentRating.Create(_partner.Id, _criterion.Id, "Financial Controls", 3, null, _raterId, Now),
        };
        _repository.Setup(r => r.ListAsync(
                It.IsAny<ISpecification<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ratings);
        _repository.Setup(r => r.CountAsync(
                It.IsAny<ISpecification<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(7);

        var result = await new ListPartnerAssessmentRatingsQueryHandler(
                _repository.Object, _partners.Object, _names.Object)
            .Handle(new ListPartnerAssessmentRatingsQuery(_partner.Id, _criterion.Id, 1, 2), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(7, result.Value.TotalCount);
        Assert.All(result.Value.Items, i => Assert.Equal(_criterion.Id.ToString(), i.Criterion.Id));
    }

    /// <summary>
    /// The read after a batch, asserted rather than assumed: the list handler is untouched by this change, and
    /// ratings that arrived together must come back carrying the same fields, paging and filtering as ratings
    /// that arrived one at a time. The rows here share a creation instant, which is what a batch produces.
    /// <para>
    /// No assertion is made about the order the batch's own rows come back in. That is deliberately
    /// unspecified — <c>Id</c> is a random v4, so pinning it here would lock in a guarantee the change declines
    /// to make.
    /// </para>
    /// </summary>
    [Fact]
    public async Task List_AfterABatch_ReturnsTheSameShapeAsSinglyRecordedRatings()
    {
        var second = Known(AssessmentCriterion.Create(PartnerTestData.DefaultPartnerTypeId, "Delivery"));

        // As a batch writes them: one instant, one author, several criteria.
        var batch = new List<PartnerAssessmentRating>
        {
            PartnerAssessmentRating.Create(_partner.Id, _criterion.Id, "Financial Controls", 5, null, _raterId, Now),
            PartnerAssessmentRating.Create(_partner.Id, second.Id, "Financial Controls", 2, "slipped twice", _raterId, Now),
        };
        _repository.Setup(r => r.ListAsync(
                It.IsAny<ISpecification<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(batch);
        _repository.Setup(r => r.CountAsync(
                It.IsAny<ISpecification<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(batch.Count);

        var result = await new ListPartnerAssessmentRatingsQueryHandler(
                _repository.Object, _partners.Object, _names.Object)
            .Handle(new ListPartnerAssessmentRatingsQuery(_partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(2, result.Value.TotalCount);

        // Every field a singly-recorded rating carried is still carried, per row. The audit timestamps are not
        // asserted here: the interceptor stamps them on save, so at this layer they are default for a batched
        // and a singly-recorded rating alike. `PartnerAssessmentRatingPersistenceTests` covers the real ones.
        Assert.All(result.Value.Items, item =>
        {
            Assert.Equal(_partner.Id, item.PartnerId);
            Assert.Equal(_raterId, item.RatedBy.Id);
            Assert.NotEqual(Guid.Empty, item.Id);
        });

        Assert.Contains(result.Value.Items, i => i.Criterion.Id == _criterion.Id.ToString() && i.Score == 5);
        Assert.Contains(result.Value.Items, i =>
            i.Criterion.Id == second.Id.ToString() && i.Score == 2 && i.Comment == "slipped twice");

        // One lookup per reference kind for the whole page, however the rows were written.
        _names.Verify(
            r => r.ResolveForListAsync(
                It.IsAny<IEnumerable<PartnerAssessmentRating>>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
