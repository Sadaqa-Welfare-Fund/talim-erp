namespace Talim.Erp.Srm.Application.Features.Projects.Services;

/// <summary>Composes the human project code `YEAR-CAMPAIGNTYPE-COUNTRY-NN` (e.g. 2026-RAM-YEM-01). Pure — the
/// handler resolves the campaign-type and country codes and the sequence, and passes them in.</summary>
public interface IProjectCodeGenerator
{
    string Compose(int year, string campaignTypeCode, string countryCode, long sequence);
}
