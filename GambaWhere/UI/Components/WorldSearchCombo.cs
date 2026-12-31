using System;
using System.Collections.Generic;
using GambaWhere.Alerting;
using PluginUI.Components;

namespace GambaWhere.UI.Components;

public static class WorldSearchCombo
{
    public static bool Draw(string id, string label, IReadOnlyList<string> worlds, ref string? selected, ref string search)
    {
        using var combo = UiSearchCombo.Begin(id, label, selected ?? HostNameMatcher.AnyWorld, ref search, "Search worlds...");
        if (!combo.Success)
            return false;

        var changed = false;
        if (combo.Option(HostNameMatcher.AnyWorld, selected == null))
        {
            selected = null;
            changed = true;
        }

        var filter = search.Trim();
        var hasMatch = false;
        foreach (var world in worlds)
        {
            if (!world.Contains(filter, StringComparison.OrdinalIgnoreCase))
                continue;

            hasMatch = true;
            var isSelected = string.Equals(world, selected, StringComparison.OrdinalIgnoreCase);
            if (!combo.Option(world, isSelected))
                continue;

            selected = world;
            changed = true;
        }

        if (!hasMatch)
            combo.Empty("No worlds match.");

        return changed;
    }
}
