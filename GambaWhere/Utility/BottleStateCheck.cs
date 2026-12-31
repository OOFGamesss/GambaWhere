using System;
using System.Collections.Generic;
using GambaWhere.Models;
using PropKit.Identity;

namespace GambaWhere.Utility;

public static class BottleStateCheck
{
    private const int MostPlayers = 200;
    private const int HighestRoll = 1_000_000;
    private const int LongestPrefix = 4;
    private const int LongestCommandName = 20;
    private const double LongestSpinSeconds = 15d;
    private const double LongestWaitSeconds = 86_400d;
    private const string PrefixSymbols = "!?.,:;+*~#$%&=-";

    public static bool IsSafe(BottleState state)
    {
        if (!IdentityHash.IsHash(state.Salt) || !IdentityHash.IsHash(state.Host))
            return false;

        if (!IsSafeRoster(state.Roster))
            return false;

        var areNamesSafe =
            IsHashOrEmpty(state.Asker)
            && IsHashOrEmpty(state.Answerer)
            && IsHashOrEmpty(state.Spinner);
        if (!areNamesSafe)
            return false;

        var areNumbersSafe =
            state.SpinNumber >= 0
            && state.Roll is >= 0 and <= HighestRoll
            && IsWithin(state.JoiningSecondsLeft, LongestWaitSeconds)
            && IsWithin(state.SecondsSpinning, LongestWaitSeconds)
            && IsWithin(state.SpinSeconds, LongestSpinSeconds)
            && IsWithin(state.AgeSeconds, LongestWaitSeconds);
        if (!areNumbersSafe)
            return false;

        return IsSafeResult(state.Result) && AreSafePrompts(state.Prompts);
    }

    private static bool IsSafeRoster(IReadOnlyList<string>? roster)
    {
        if (roster == null || roster.Count > MostPlayers)
            return false;

        var seen = new HashSet<string>();
        foreach (var player in roster)
        {
            if (!IdentityHash.IsHash(player) || !seen.Add(player))
                return false;
        }

        return true;
    }

    private static bool IsSafeResult(BottleResult? result)
    {
        if (result == null)
            return true;

        var areNamesSafe =
            IsHashOrEmpty(result.Spinner)
            && IsHashOrEmpty(result.NextSpinner)
            && IsHashOrEmpty(result.Asker)
            && IsHashOrEmpty(result.Landed);
        if (!areNamesSafe)
            return false;

        return result.Roll is >= 0 and <= HighestRoll && result.LandedNumber is >= 0 and <= MostPlayers;
    }

    private static bool AreSafePrompts(BottlePrompts? prompts)
    {
        if (prompts == null)
            return true;

        return IsPlainPrefix(prompts.Prefix)
            && IsPlainWord(prompts.Spill)
            && IsPlainWord(prompts.Shake)
            && IsPlainWord(prompts.Pop);
    }

    private static bool IsPlainPrefix(string? prefix)
    {
        if (string.IsNullOrEmpty(prefix) || prefix.Length > LongestPrefix)
            return false;

        foreach (var character in prefix)
        {
            var isAllowed = char.IsAsciiLetterOrDigit(character) || PrefixSymbols.Contains(character, StringComparison.Ordinal);
            if (!isAllowed)
                return false;
        }

        return true;
    }

    private static bool IsPlainWord(string? word)
    {
        if (string.IsNullOrEmpty(word) || word.Length > LongestCommandName)
            return false;

        foreach (var character in word)
        {
            if (!char.IsLetterOrDigit(character))
                return false;
        }

        return true;
    }

    private static bool IsHashOrEmpty(string? text) => text is "" || IdentityHash.IsHash(text);

    private static bool IsWithin(double number, double largest) =>
        double.IsFinite(number) && number >= 0d && number <= largest;
}
