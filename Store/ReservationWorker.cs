public sealed class ReservationWorker(IServiceScopeFactory factory, TimeProvider clock,
    ILogger<ReservationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        do
        {
            try
            {
                await using var scope = factory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<Reservations>()
                    .ExpireAsync(clock.GetUtcNow().UtcDateTime, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { logger.LogWarning(ex, "Reservation cleanup will retry"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
