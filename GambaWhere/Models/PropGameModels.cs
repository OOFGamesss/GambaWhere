using System;
using PropKit.Table;

namespace GambaWhere.Models;

public enum PropGameStage
{
    Joining,
    Playing,
    Leaving,
    Closed,
}

public readonly record struct PlayerIdentity(string Name, string World)
{
    public bool IsSamePlayer(PlayerIdentity other)
    {
        if (!Name.Equals(other.Name, StringComparison.OrdinalIgnoreCase))
            return false;

        var isWorldUnknown = World.Length == 0 || other.World.Length == 0;
        return isWorldUnknown || World.Equals(other.World, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed record NearbyGame(NearbyListing Listing, bool IsOwn, string HostName);
