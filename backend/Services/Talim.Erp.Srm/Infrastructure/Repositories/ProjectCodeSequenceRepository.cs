using Microsoft.EntityFrameworkCore;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Atomic upsert on the ProjectCodeSequence table: insert 1 or increment, returning the new value.
/// Runs inside the create transaction; the row lock serialises concurrent creates in the same campaign.</summary>
public sealed class ProjectCodeSequenceRepository(SrmDbContext dbContext) : IProjectCodeSequenceRepository
{
    private readonly SrmDbContext _dbContext = dbContext;

    public async Task<long> GetNextForCampaignAsync(Guid campaignId, CancellationToken cancellationToken)
    {
        var result = await _dbContext.Database
            .SqlQuery<long>($"""
                INSERT INTO "ProjectCodeSequence" ("CampaignId", "NextValue") VALUES ({campaignId}, 1)
                ON CONFLICT ("CampaignId") DO UPDATE SET "NextValue" = "ProjectCodeSequence"."NextValue" + 1
                RETURNING "NextValue"
                """)
            .ToListAsync(cancellationToken);
        return result[0];
    }
}
