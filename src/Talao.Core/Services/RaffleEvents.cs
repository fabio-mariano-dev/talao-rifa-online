using Microsoft.Extensions.Logging;

namespace Talao.Core.Services;

public sealed class RaffleEvents(ILogger<RaffleEvents> logger)
{
    public event Action<int>? Changed;

    public void Publish(int raffleId)
    {
        var handlers = Changed;
        if (handlers is null)
            return;

        foreach (var handler in handlers.GetInvocationList().Cast<Action<int>>())
        {
            try
            {
                handler(raffleId);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Falha ao notificar alteração da rifa {RaffleId}", raffleId);
            }
        }
    }
}
