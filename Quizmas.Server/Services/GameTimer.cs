using Microsoft.AspNetCore.SignalR;
using Quizmas.Server.Hubs;

namespace Quizmas.Server.Services;

public class GameTimer(GameService games, IHubContext<GameHub> hub, ILogger<GameTimer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var update in games.Tick())
            {
                try
                {
                    await GameHub.BroadcastAsync(hub.Clients, update, stoppingToken);
                }
                catch (IOException ex)
                {
                    logger.LogWarning(ex, "Could not broadcast the game clock.");
                }
            }
        }
    }
}
