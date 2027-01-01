using System.Collections.Generic;
using Dalamud.Interface;

namespace GambaWhere.Games;

public sealed record PropGame(
    string Key,
    string Title,
    string PasswordLabel,
    string PasswordHint,
    int PasswordLength)
{
    public PropGameWording Wording { get; init; } = new();
}

public static class PropGames
{
    public const string SpinTheBottleKey = "spin-the-bottle";
    public const string EorzeaLotteryKey = "eorzea-lottery";

    private static readonly PropGameWording LotteryWording = new()
    {
        JoinIcon = FontAwesomeIcon.TicketAlt,
        Join = "Open the Lottery",
        Open = "Open the Lottery",
        JoinedBadge = "",
        OpenBadge = "TICKETS ON SALE",
        ClosedBadge = "SALES CLOSED",
        ClosedNote = "Ticket sales are closed, but you can watch the draw.",
        Summary = "Anyone can watch. Sign in to buy tickets.",
    };

    private static readonly IReadOnlyList<PropGame> All =
    [
        new(SpinTheBottleKey, "Spin the Bottle", "Code from the host", "ABCD", 4),
        new(EorzeaLotteryKey, "Eorzea Lottery", "", "", 0) { Wording = LotteryWording },
    ];

    public static PropGame? Find(string key)
    {
        foreach (var game in All)
        {
            if (game.Key == key)
                return game;
        }

        return null;
    }
}
