namespace Talim.Erp.Srm.Application.Features.Projects.Services;

/// <summary>Mirrors sadaqa's AssetTagGenerator structure — the composition is trivial and centralised so the
/// format lives in one place.</summary>
public sealed class ProjectCodeGenerator : IProjectCodeGenerator
{
    public string Compose(int year, string campaignTypeCode, string countryCode, long sequence) =>
        $"{year}-{campaignTypeCode.ToUpperInvariant()}-{countryCode.ToUpperInvariant()}-{sequence:D2}";
}
