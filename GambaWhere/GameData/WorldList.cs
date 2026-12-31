using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace GambaWhere.GameData;

public static class WorldList
{
    private static string[]? _cache;

    public static string[] Public(IDataManager data)
    {
        if (_cache != null)
            return _cache;

        var names = new List<string>();

        foreach (var world in data.GetExcelSheet<World>())
        {
            if (!world.IsPublic)
                continue;

            var name = world.Name.ToString();
            if (string.IsNullOrWhiteSpace(name))
                continue;

            names.Add(name);
        }

        names.Sort(StringComparer.OrdinalIgnoreCase);
        _cache = names.ToArray();
        return _cache;
    }
}
