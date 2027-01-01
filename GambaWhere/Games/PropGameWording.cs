using Dalamud.Interface;

namespace GambaWhere.Games;

public sealed record PropGameWording
{
    public FontAwesomeIcon JoinIcon { get; init; } = FontAwesomeIcon.UserPlus;

    public string Join { get; init; } = "Join";

    public string Open { get; init; } = "Open the Game";

    public string JoinedBadge { get; init; } = "JOINED";

    public string OpenBadge { get; init; } = "JOINING OPEN";

    public string ClosedBadge { get; init; } = "JOINING CLOSED";

    public string ClosedNote { get; init; } =
        "Joining is closed, but you can watch. You are added when the host opens it again.";

    public string Summary { get; init; } = "";
}
