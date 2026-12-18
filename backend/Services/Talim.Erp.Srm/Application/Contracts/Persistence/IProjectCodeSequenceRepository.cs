namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>The per-campaign project-code counter. Advanced by an atomic upsert inside the create transaction,
/// so concurrent creates in the same campaign serialise on the row lock and a delete never lowers it.</summary>
public interface IProjectCodeSequenceRepository
{
    Task<long> GetNextForCampaignAsync(Guid campaignId, CancellationToken cancellationToken);
}
