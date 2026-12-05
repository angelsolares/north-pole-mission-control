using Microsoft.AspNetCore.SignalR;
using NorthPole.Core.Workshop;

namespace NorthPole.Api.Workshop;

/// <summary>One frame of the live floor: the full state plus the log lines since the previous frame.</summary>
public sealed record WorkshopFrame(WorkshopSnapshot Snapshot, IReadOnlyList<WorkshopEvent> Events, int Viewers);

/// <summary>Strongly typed client contract, so server code cannot misspell a client method.</summary>
public interface IWorkshopClient
{
    Task Frame(WorkshopFrame frame);
}

/// <summary>
/// Read-only real-time channel. The server pushes frames; clients never send commands over it
/// (commands go through the rate-limited HTTP API instead).
/// </summary>
public sealed class WorkshopHub(WorkshopEngine engine, ViewerTracker viewers, ActivityFeed feed) : Hub<IWorkshopClient>
{
    public const string Route = "/hubs/workshop";

    public override async Task OnConnectedAsync()
    {
        viewers.Connected();
        await Clients.Caller.Frame(new WorkshopFrame(engine.Snapshot(), feed.Recent(), viewers.Viewers));
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        viewers.Disconnected();
        return base.OnDisconnectedAsync(exception);
    }
}
