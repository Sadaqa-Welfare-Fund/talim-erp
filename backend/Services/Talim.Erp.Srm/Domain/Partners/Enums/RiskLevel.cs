using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Partners.Enums;

public sealed class RiskLevel : SmartEnum<RiskLevel>, ICatalogue
{
    /// <summary>
    /// Nobody has assessed this partner. Distinct from <see cref="Low"/> by design: an absent judgement is not
    /// a favourable one, and reading it as Low is the false negative this member exists to remove.
    /// <para>
    /// <c>Value = 0</c> puts it before <see cref="Low"/>, so the statistics axis — which orders a closed enum by
    /// member value — renders it first rather than after <see cref="Critical"/>.
    /// </para>
    /// <para>
    /// Safe to model as a member rather than as a synthetic bucket only because nothing writes this field: the
    /// level is derived from the score alone. Were a write path ever reintroduced, this member would become
    /// assignable, and "not assessed" would degrade into "assessed as nothing".
    /// </para>
    /// </summary>
    public static readonly RiskLevel Unassessed = new(nameof(Unassessed), "Not assessed", 0);

    public static readonly RiskLevel Low = new(nameof(Low), "Low", 1);
    public static readonly RiskLevel Medium = new(nameof(Medium), "Medium", 2);
    public static readonly RiskLevel High = new(nameof(High), "High", 3);
    public static readonly RiskLevel Critical = new(nameof(Critical), "Critical", 4);

    private RiskLevel(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }

    /// <summary>
    /// The one definition of the score-to-risk mapping. Pure — no repository, no context, no clock — so the
    /// aggregate, the tests and the backfill's verification all reach the same answer through the same code.
    /// <para>
    /// The lower bound of each band is inclusive: 4.00 is <see cref="Low"/>, 3.99 is <see cref="Medium"/>.
    /// </para>
    /// <para>
    /// The cut points are a business decision, not a technical one. Changing them here changes the derivation
    /// everywhere except the backfill migration, which carries its own copy in SQL and is held to this function
    /// by an integration test.
    /// </para>
    /// </summary>
    public static RiskLevel ForScore(decimal? score) => score switch
    {
        null => Unassessed,
        >= 4.0m => Low,
        >= 3.0m => Medium,
        >= 2.0m => High,
        _ => Critical,
    };
}
