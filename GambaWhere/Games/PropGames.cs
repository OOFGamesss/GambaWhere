using System.Collections.Generic;

namespace GambaWhere.Games;

public sealed record PropGame(
    string Key,
    string Title,
    string PasswordLabel,
    string PasswordHint,
    int PasswordLength);

public static class PropGames
{
    public const string SpinTheBottleKey = "spin-the-bottle";

    private static readonly IReadOnlyList<PropGame> All =
    [
        new(SpinTheBottleKey, "Spin the Bottle", "Code from the host", "ABCD", 4),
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
