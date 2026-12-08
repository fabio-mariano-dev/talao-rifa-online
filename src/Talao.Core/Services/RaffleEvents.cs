using Microsoft.Extensions.Logging;

namespace Talao.Core.Services;

/// <summary>
/// In-process notification of changes to a raffle. Open pages subscribe and refresh, which is
/// what makes the number board update live for every visitor. A single application instance is assumed.
/// </summary>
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
                // One broken subscriber must not stop the others from being notified.
                logger.LogWarning(ex, "Falha ao notificar alteração da rifa {RaffleId}", raffleId);
            }
        }
    }
}
