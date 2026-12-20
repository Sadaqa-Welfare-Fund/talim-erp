using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Partners.Enums;

/// <summary>
/// The role a program-area reference plays on a partner. One partner can reference the same program area
/// in several roles; the (partner, program area, role) triple is unique. Exposed through the catalogue
/// directory so clients never hardcode the role list.
/// </summary>
public sealed class ProgramAreaRole : SmartEnum<ProgramAreaRole>, ICatalogue
{
    public static readonly ProgramAreaRole Serves = new(nameof(Serves), "Serves", 1);
    public static readonly ProgramAreaRole RecommendedFor = new(nameof(RecommendedFor), "Recommended For", 2);
    public static readonly ProgramAreaRole CautionFor = new(nameof(CautionFor), "Caution For", 3);
    public static readonly ProgramAreaRole AvoidFor = new(nameof(AvoidFor), "Avoid For", 4);

    private ProgramAreaRole(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
