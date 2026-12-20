using RenderFarm.Logic;

namespace RenderFarm.Web;

public sealed class SchedulerHostedService : BackgroundService
{
    private readonly Scheduler _scheduler;
    private readonly ILogger<SchedulerHostedService> _log;

    public SchedulerHostedService(Scheduler scheduler, ILogger<SchedulerHostedService> log)
    {
        _scheduler = scheduler;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield(); //nie blokuj startu hosta
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _scheduler.RunAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Scheduler Loop Stopped With Error - restart in 1 s.");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), ct);
                }
                catch (OperationCanceledException)
                {
                }
            }
        }
    }
}
