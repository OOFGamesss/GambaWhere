using System;
using System.Collections.Generic;
using System.Text;

namespace GambaWhere.Alerting;

public static class HostNameMatcher
{
    public const string AnyWorld = "Any world";

    public static string Normalise(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;

        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (ch is '\'' or '’' or '-' or '.' or ',')
                continue;

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(char.ToLowerInvariant(ch));
        }

        return builder.ToString();
    }

    public static string BuildEntry(string firstName, string lastName, string? world)
        => BuildEntry($"{firstName.Trim()} {lastName.Trim()}", world);

    public static string BuildEntry(string fullName, string? world)
    {
        var name = fullName.Trim();
        return string.IsNullOrWhiteSpace(world) ? name : $"{name}@{world.Trim()}";
    }

    public static void ParseEntry(string entry, out string name, out string? world)
    {
        var idx = entry.LastIndexOf('@');
        if (idx < 0)
        {
            name = entry.Trim();
            world = null;
            return;
        }

        name = entry[..idx].Trim();
        world = entry[(idx + 1)..].Trim();
        if (world.Length == 0)
            world = null;
    }

    public static string DisplayText(string entry)
    {
        ParseEntry(entry, out var name, out var world);
        return world == null ? $"{name} ({AnyWorld})" : $"{name} ({world})";
    }

    public static bool Matches(string entry, string? characterName)
    {
        if (string.IsNullOrWhiteSpace(characterName))
            return false;

        ParseEntry(entry, out var entryName, out var entryWorld);
        if (entryName.Length == 0)
            return false;

        SplitCharacterName(characterName, out var eventName, out var eventWorld);

        if (!string.Equals(Normalise(entryName), Normalise(eventName), StringComparison.Ordinal))
            return false;

        if (entryWorld == null)
            return true;

        return string.Equals(Normalise(entryWorld), Normalise(eventWorld), StringComparison.Ordinal);
    }

    public static bool MatchesAny(IEnumerable<string> entries, string? characterName)
    {
        foreach (var entry in entries)
        {
            if (Matches(entry, characterName))
                return true;
        }

        return false;
    }

    public static bool IsWatched(IEnumerable<AlertRule> rules, string characterName)
    {
        foreach (var rule in rules)
        {
            if (MatchesAny(rule.HostNames, characterName))
                return true;
        }

        return false;
    }

    public static string MatchKey(string entry)
    {
        ParseEntry(entry, out var name, out var world);
        return world == null ? Normalise(name) : $"{Normalise(name)}@{Normalise(world)}";
    }

    private static void SplitCharacterName(string characterName, out string name, out string world)
    {
        var trimmed = characterName.Trim();
        var idx = trimmed.LastIndexOf(' ');

        if (idx <= 0)
        {
            name = trimmed;
            world = string.Empty;
            return;
        }

        name = trimmed[..idx].Trim();
        world = trimmed[(idx + 1)..].Trim();
    }
}
