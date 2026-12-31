using System;
using System.Collections.Generic;
using PropKit.Identity;

namespace GambaWhere.Utility;

public static class RosterLine
{
    private const string Prefix = "Players:";
    private const string PagedPrefix = "Players (";
    private const string PagedHeaderEnd = "):";
    private const string Separator = " | ";

    public static List<string> ReadNames(string text)
    {
        var names = new List<string>();
        var body = FindBody(text.Trim());
        if (body.Length == 0)
            return names;

        foreach (var entry in body.Split(Separator, StringSplitOptions.RemoveEmptyEntries))
        {
            var name = ReadEntryName(entry.Trim());
            if (name.Length > 0)
                names.Add(name);
        }

        return names;
    }

    private static string FindBody(string text)
    {
        if (text.StartsWith(Prefix, StringComparison.Ordinal))
            return text[Prefix.Length..];

        if (!text.StartsWith(PagedPrefix, StringComparison.Ordinal))
            return "";

        var headerEnd = text.IndexOf(PagedHeaderEnd, StringComparison.Ordinal);
        return headerEnd < 0 ? "" : text[(headerEnd + PagedHeaderEnd.Length)..];
    }

    private static string ReadEntryName(string entry)
    {
        var dot = entry.IndexOf('.');
        if (dot <= 0 || !int.TryParse(entry[..dot], out _))
            return "";

        return PlayerNames.Normalise(entry[(dot + 1)..]);
    }
}
