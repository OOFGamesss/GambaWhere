using System;
using System.Collections.Generic;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Components;

internal static class RuleList
{
    internal static void Draw(Dictionary<string, object> rules)
    {
        using var id = ImRaii.PushId("rules");
        using var list = UiList.Begin();

        foreach (var rule in rules)
        {
            var label = RuleKeyFormatting.FormatDisplayKey(rule.Key);
            var value = EventCardRenderer.FormatRuleValue(rule.Value, rule.Key);
            DrawRule(rule.Key, label, value);
        }
    }

    internal static void DrawLink(string id, string url)
    {
        if (UiButton.Draw(id, FontAwesomeIcon.ExternalLinkAlt, url, Variant.Secondary, tooltip: $"Open in browser:\n{url}"))
            OpenBrowser.TryOpen(url);
    }

    private static void DrawRule(string id, string label, string value)
    {
        using var columns = UiColumns.Begin(id, [1f, 1f], 0f);
        UiText.Draw(label, Tone.Muted);
        columns.Next();

        if (IsLink(value))
            DrawLink("link", value);
        else
            UiText.Draw(value, Tone.Primary);
    }

    private static bool IsLink(string value) =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}
