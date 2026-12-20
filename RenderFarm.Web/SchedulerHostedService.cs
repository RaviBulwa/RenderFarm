using RenderFarm.Logic;

namespace RenderFarm.Web;

//Uruchamia planiste w tle razem z aplikacja. Jesli petla planisty wywroci sie na wyjatku
//(np. chwilowy problem z baza), logujemy i startujemy ja ponownie zamiast zostawic farme bez planisty.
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
                _log.LogError(ex, "Petla planisty przerwana bledem - restart za 1 s.");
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
