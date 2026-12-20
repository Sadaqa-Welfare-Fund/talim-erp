using Talim.Erp.Identity.Infrastructure.Jobs;
using Ardalis.Result;
using Mediator;
using Microsoft.Extensions.Logging;
using Quartz;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.TriggerUserSync;

public sealed class TriggerUserSyncCommandHandler(
    ISchedulerFactory schedulerFactory,
    ILogger<TriggerUserSyncCommandHandler> logger)
    : IRequestHandler<TriggerUserSyncCommand, Result>
{
    private readonly ISchedulerFactory _schedulerFactory = schedulerFactory;
    private readonly ILogger<TriggerUserSyncCommandHandler> _logger = logger;

    public async ValueTask<Result> Handle(TriggerUserSyncCommand request, CancellationToken cancellationToken)
    {
        var scheduler = await _schedulerFactory.GetScheduler(cancellationToken);
        var jobKey = new JobKey(KeycloakUserSyncJob.JobIdentity);

        if (!await scheduler.CheckExists(jobKey, cancellationToken))
        {
            return Result.Error("User sync job is not registered.");
        }

        // Fire-and-return: DisallowConcurrentExecution coalesces a trigger during an in-flight run, and the job
        // records its own history/issues — so there is nothing to await here.
        await scheduler.TriggerJob(jobKey, cancellationToken);
        _logger.LogInformation("Manual Keycloak user sync triggered.");

        return Result.Success();
    }
}
