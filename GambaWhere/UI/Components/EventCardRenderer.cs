using System;
using System.Numerics;
using System.Text.Json;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Theme;

namespace GambaWhere.UI.Components;

public static class EventCardRenderer
{
    public static string FormatDisplayName(string characterName)
    {
        var lastSpace = characterName.LastIndexOf(' ');
        return lastSpace > 0
            ? $"{characterName[..lastSpace]}@{characterName[(lastSpace + 1)..]}"
            : characterName;
    }

    public static void DrawBreakBadge() => UiBadge.Status("On Break", Tone.Warning);

    public static (Vector4 bg, Vector4 text) GetGameTypeColors(string gameType) =>
        GameTypeColours.ForGame(gameType);

    public static string FormatRuleValue(object? value, string key = "")
    {
        var isOdds = key.Contains("odds", StringComparison.OrdinalIgnoreCase);

        string formatted;
        if (value is JsonElement el)
        {
            formatted = el.ValueKind switch
            {
                JsonValueKind.True => "Yes",
                JsonValueKind.False => "No",
                JsonValueKind.Number when el.TryGetInt64(out var i) => i.ToString("N0"),
                JsonValueKind.Number when el.TryGetDouble(out var d) => d.ToString("N2"),
                _ => el.ToString()
            };
        }
        else
        {
            formatted = value switch
            {
                bool b => b ? "Yes" : "No",
                int i  => i.ToString("N0"),
                long l => l.ToString("N0"),
                float f  => isOdds ? f.ToString("N2") : f.ToString("N0"),
                double d => isOdds ? d.ToString("N2") : d.ToString("N0"),
                _ => value?.ToString() ?? "-"
            };
        }

        var result = isOdds ? formatted + "x" : formatted;
        if (ShouldAppendGilSuffix(key) && TryGetWholeRuleNumber(value, out var whole) && whole > 1000)
            result += " gil";

        return result;
    }

    private static bool ShouldAppendGilSuffix(string key) =>
        !key.Contains("odds", StringComparison.OrdinalIgnoreCase)
        && !key.Equals("playerCount", StringComparison.OrdinalIgnoreCase)
        && !key.Equals("cardsSold", StringComparison.OrdinalIgnoreCase);

    private static bool TryGetWholeRuleNumber(object? value, out long whole)
    {
        whole = 0;
        switch (value)
        {
            case int i:
                whole = i;
                return true;
            case long l:
                whole = l;
                return true;
            case float f when Math.Abs(f - MathF.Round(f)) < 0.0001f:
                whole = (long)MathF.Round(f);
                return true;
            case double d when Math.Abs(d - Math.Round(d)) < 0.0000001:
                whole = (long)Math.Round(d);
                return true;
            case JsonElement el when el.ValueKind == JsonValueKind.Number:
                if (el.TryGetInt64(out var li))
                {
                    whole = li;
                    return true;
                }
                if (el.TryGetDouble(out var du) && Math.Abs(du - Math.Round(du)) < 0.0000001)
                {
                    whole = (long)Math.Round(du);
                    return true;
                }
                return false;
            default:
                return false;
        }
    }
}
