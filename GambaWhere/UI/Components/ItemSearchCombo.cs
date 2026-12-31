using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Lumina.Excel.Sheets;
using PluginUI.Components;

namespace GambaWhere.UI.Components;

public static class ItemSearchCombo
{
    private const string NoItem = "(None)";
    private const string UnknownItem = "(Unknown)";
    private const int MaximumShown = 200;

    private static Dictionary<uint, string>? _itemById;
    private static List<(uint Id, string Name)>? _allSorted;
    private static List<(uint Id, string Name)> _filtered = [];
    private static string _search = string.Empty;
    private static string _appliedSearch = string.Empty;
    private static uint? _openId;

    public static string? GetItemName(uint itemId) =>
        itemId == 0 ? null : _itemById?.GetValueOrDefault(itemId);

    public static void Draw(string id, string label, ref uint selectedItemId)
    {
        EnsureLoaded();

        var comboId = ImGui.GetID(id);
        var value = selectedItemId == 0 ? NoItem : _itemById!.GetValueOrDefault(selectedItemId, UnknownItem);
        using var combo = UiSearchCombo.Begin(id, label, value, ref _search, "Search items...");
        if (!combo.Success)
        {
            ForgetSearch(comboId);
            return;
        }

        _openId = comboId;
        if (_search != _appliedSearch)
            RefreshFilter();

        if (combo.Option(NoItem, selectedItemId == 0))
            selectedItemId = 0;

        foreach (var (itemId, name) in _filtered)
        {
            using var optionId = ImRaii.PushId((int)itemId);
            if (combo.Option(name, selectedItemId == itemId))
                selectedItemId = itemId;
        }

        if (_filtered.Count == 0)
            combo.Empty("No items match.");
    }

    private static void ForgetSearch(uint comboId)
    {
        if (_openId != comboId)
            return;

        _openId = null;
        _search = string.Empty;
    }

    private static void EnsureLoaded()
    {
        if (_allSorted != null) return;

        _itemById = [];
        _allSorted = [];

        var sheet = GambaWhere.DataManager.GetExcelSheet<Item>();
        foreach (var row in sheet)
        {
            if (row.RowId == 0) continue;
            var name = row.Name.ToString();
            if (string.IsNullOrEmpty(name)) continue;
            _itemById[row.RowId] = name;
            _allSorted.Add((row.RowId, name));
        }

        _allSorted.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        RefreshFilter();
    }

    private static void RefreshFilter()
    {
        _appliedSearch = _search;
        _filtered = _allSorted!
            .Where(x => x.Name.Contains(_search.Trim(), StringComparison.OrdinalIgnoreCase))
            .Take(MaximumShown)
            .ToList();
    }
}
