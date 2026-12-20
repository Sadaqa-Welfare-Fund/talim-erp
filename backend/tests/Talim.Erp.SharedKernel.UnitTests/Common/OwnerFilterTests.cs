using System.Linq.Expressions;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.SharedKernel.UnitTests.Common;

/// <summary>
/// Tests the fold directly rather than through a list specification. Composing expression trees is the part of
/// this that can look correct and not be — a body left on its own lambda parameter compiles, passes anything
/// evaluated in memory, and fails only when a query provider tries to read it — so the fold earns assertions
/// that do not depend on any aggregate.
/// </summary>
public class OwnerFilterTests
{
    /// <summary>A stand-in for a polymorphic-owner aggregate: two owner columns, exactly one of them set.</summary>
    private sealed record Record(Guid? PartnerId = null, Guid? ProjectId = null, string Name = "");

    private static readonly Guid PartnerA = Guid.NewGuid();
    private static readonly Guid ProjectB = Guid.NewGuid();

    private static (IEnumerable<Guid>?, Func<List<Guid>, Expression<Func<Record, bool>>>)
        Partners(params Guid[]? ids) =>
        (ids, set => r => r.PartnerId != null && set.Contains(r.PartnerId.Value));

    private static (IEnumerable<Guid>?, Func<List<Guid>, Expression<Func<Record, bool>>>)
        Projects(params Guid[]? ids) =>
        (ids, set => r => r.ProjectId != null && set.Contains(r.ProjectId.Value));

    private static List<string> Matching(
        Expression<Func<Record, bool>>? predicate,
        params Record[] source) =>
        source.Where(predicate!.Compile()).Select(r => r.Name).Order().ToList();

    /// <summary>No kind named means no criterion at all — the caller emits no <c>Where</c>, and a list with no
    /// owner filter stays unfiltered rather than becoming a filter that matches nothing.</summary>
    [Fact]
    public void AnyNamedKind_WithNoKinds_IsNull()
    {
        Assert.Null(OwnerFilter.AnyNamedKind<Record>());
    }

    [Fact]
    public void AnyNamedKind_WhenEveryKindIsAbsentOrEmpty_IsNull()
    {
        Assert.Null(OwnerFilter.AnyNamedKind(Partners(null), Projects([])));
        Assert.Null(OwnerFilter.AnyNamedKind(Partners(Guid.Empty), Projects(Guid.Empty)));
    }

    /// <summary>The property every request that exists today depends on: folding one predicate is that
    /// predicate. If this drifts, every single-owner list changes its answer.</summary>
    [Fact]
    public void AnyNamedKind_WithOneKind_KeepsThatKindsMeaning()
    {
        var onPartner = new Record(PartnerId: PartnerA, Name: "on-partner");
        var onProject = new Record(ProjectId: ProjectB, Name: "on-project");
        var elsewhere = new Record(PartnerId: Guid.NewGuid(), Name: "elsewhere");

        var predicate = OwnerFilter.AnyNamedKind(Partners(PartnerA));

        Assert.Equal(["on-partner"], Matching(predicate, onPartner, onProject, elsewhere));
    }

    /// <summary>The defect this whole change is about: two kinds must admit the union. ANDed, this returns
    /// nothing, because no record carries two owners.</summary>
    [Fact]
    public void AnyNamedKind_WithTwoKinds_AdmitsTheUnionAndNothingElse()
    {
        var onPartner = new Record(PartnerId: PartnerA, Name: "on-partner");
        var onProject = new Record(ProjectId: ProjectB, Name: "on-project");
        var otherPartner = new Record(PartnerId: Guid.NewGuid(), Name: "other-partner");
        var otherProject = new Record(ProjectId: Guid.NewGuid(), Name: "other-project");

        var predicate = OwnerFilter.AnyNamedKind(Partners(PartnerA), Projects(ProjectB));

        Assert.Equal(
            ["on-partner", "on-project"],
            Matching(predicate, onPartner, onProject, otherPartner, otherProject));
    }

    [Fact]
    public void AnyNamedKind_FoldsEveryIdOfEveryNamedKind()
    {
        var secondPartner = Guid.NewGuid();
        var first = new Record(PartnerId: PartnerA, Name: "first");
        var second = new Record(PartnerId: secondPartner, Name: "second");
        var project = new Record(ProjectId: ProjectB, Name: "project");
        var unrelated = new Record(PartnerId: Guid.NewGuid(), Name: "unrelated");

        var predicate = OwnerFilter.AnyNamedKind(Partners(PartnerA, secondPartner), Projects(ProjectB));

        Assert.Equal(["first", "project", "second"], Matching(predicate, first, second, project, unrelated));
    }

    /// <summary>
    /// An unnamed kind must do nothing at all — and "nothing" has two halves. It must not widen, which is the
    /// obvious one, and it must not restrict, which is the one a hand-written guard drops: an empty id set
    /// turned into a disjunct matches no record, and ANDed into the group it would empty the whole result.
    /// </summary>
    [Fact]
    public void AnyNamedKind_AnUnnamedKind_NeitherWidensNorRestricts()
    {
        var onPartner = new Record(PartnerId: PartnerA, Name: "on-partner");
        var onProject = new Record(ProjectId: ProjectB, Name: "on-project");

        var named = OwnerFilter.AnyNamedKind(Partners(PartnerA));
        var namedWithEmptyNeighbour = OwnerFilter.AnyNamedKind(Partners(PartnerA), Projects([]));

        // Does not restrict: the partner still matches with an empty project filter beside it.
        Assert.Equal(["on-partner"], Matching(namedWithEmptyNeighbour, onPartner, onProject));

        // Does not widen: the answer is the same as if the empty kind had not been passed at all.
        Assert.Equal(Matching(named, onPartner, onProject), Matching(namedWithEmptyNeighbour, onPartner, onProject));
    }

    /// <summary>Empty ids are dropped rather than rejected, so a kind carrying only empties is an unnamed kind
    /// and a kind carrying one real id alongside them is named by that id alone.</summary>
    [Fact]
    public void AnyNamedKind_DropsEmptyIdsWithinAKind()
    {
        var onPartner = new Record(PartnerId: PartnerA, Name: "on-partner");
        var unowned = new Record(Name: "unowned");

        var predicate = OwnerFilter.AnyNamedKind(Partners(PartnerA, Guid.Empty));

        Assert.Equal(["on-partner"], Matching(predicate, onPartner, unowned));
    }

    /// <summary>The rebinding is what this class exists for. A fold that left each body on its own parameter
    /// still evaluates in memory, so the assertion has to be about the tree: one lambda parameter, and every
    /// reference inside pointing at it.</summary>
    [Fact]
    public void AnyNamedKind_FoldsOntoASingleLambdaParameter()
    {
        var predicate = OwnerFilter.AnyNamedKind(Partners(PartnerA), Projects(ProjectB));

        Assert.NotNull(predicate);
        var parameter = Assert.Single(predicate.Parameters);
        Assert.Empty(new ForeignParameterCollector(parameter).Find(predicate.Body));
    }

    /// <summary>Collects any parameter in a body that the lambda does not declare — the exact residue a missing
    /// rebind leaves, and the reason a query provider would refuse the tree.</summary>
    private sealed class ForeignParameterCollector(ParameterExpression declared)
        : ExpressionVisitor
    {
        private readonly ParameterExpression _declared = declared;
        private readonly List<ParameterExpression> _foreign = [];

        public IReadOnlyList<ParameterExpression> Find(
            Expression body)
        {
            Visit(body);
            return _foreign;
        }

        protected override Expression VisitParameter(
            ParameterExpression node)
        {
            if (node != _declared)
            {
                _foreign.Add(node);
            }

            return base.VisitParameter(node);
        }
    }
}
