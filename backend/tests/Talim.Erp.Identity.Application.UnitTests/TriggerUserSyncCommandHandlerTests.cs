using Talim.Erp.Identity.Application.Features.Users.Commands.TriggerUserSync;
using Talim.Erp.Identity.Infrastructure.Jobs;
using Ardalis.Result;
using Microsoft.Extensions.Logging.Abstractions;
using Quartz;

namespace Talim.Erp.Identity.Application.UnitTests;

public sealed class TriggerUserSyncCommandHandlerTests
{
    private static (TriggerUserSyncCommandHandler handler, Mock<IScheduler> scheduler) Build(bool jobExists)
    {
        var scheduler = new Mock<IScheduler>();
        scheduler.Setup(s => s.CheckExists(It.IsAny<JobKey>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(jobExists);

        var factory = new Mock<ISchedulerFactory>();
        factory.Setup(f => f.GetScheduler(It.IsAny<CancellationToken>())).ReturnsAsync(scheduler.Object);

        return (new TriggerUserSyncCommandHandler(factory.Object, NullLogger<TriggerUserSyncCommandHandler>.Instance), scheduler);
    }

    [Fact]
    public async Task Triggers_job_when_registered()
    {
        var (handler, scheduler) = Build(jobExists: true);

        var result = await handler.Handle(new TriggerUserSyncCommand(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        scheduler.Verify(
            s => s.TriggerJob(It.Is<JobKey>(k => k.Name == KeycloakUserSyncJob.JobIdentity), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Returns_error_and_does_not_trigger_when_job_missing()
    {
        var (handler, scheduler) = Build(jobExists: false);

        var result = await handler.Handle(new TriggerUserSyncCommand(), CancellationToken.None);

        Assert.Equal(ResultStatus.Error, result.Status);
        scheduler.Verify(s => s.TriggerJob(It.IsAny<JobKey>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
