using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.Games;

public interface IRuleConfig
{
    string GameType { get; }

    bool HasFields { get; }

    bool Draw();

    Dictionary<string, object> ToApiPayload();

    void LoadFromPreset(Dictionary<string, object> values);

    Dictionary<string, object> SaveToPreset();
}

public sealed class DataRuleConfig : IRuleConfig
{
    private const float MinimumFieldWidth = 190f;
    private const int MaximumColumns = 4;
    private const float OddsStep = 0.1f;
    private const int OddsDecimals = 2;

    private static readonly float[][] Weights = [[1f], [1f, 1f], [1f, 1f, 1f], [1f, 1f, 1f, 1f]];

    private readonly string _categoryKey;
    private readonly IReadOnlyList<RuleField> _fields;
    private readonly string? _emptyMessage;
    private readonly Dictionary<string, object> _values = new();

    public DataRuleConfig(string categoryKey, IReadOnlyList<RuleField> manualFields, string? emptyMessage)
    {
        _categoryKey = categoryKey;
        _fields = manualFields;
        _emptyMessage = emptyMessage;

        foreach (var field in _fields)
            _values[field.Name] = InitialValue(field);
    }

    public string GameType => _categoryKey;

    public bool HasFields => _fields.Count > 0;

    public bool Draw()
    {
        if (_fields.Count == 0)
        {
            UiText.Draw(_emptyMessage ?? "This game has no configurable rules.", Tone.Muted);
            return false;
        }

        using var id = ImRaii.PushId(_categoryKey);
        var changed = DrawGrid("fields", false);
        changed |= DrawGrid("toggles", true);
        return changed;
    }

    public Dictionary<string, object> ToApiPayload()
    {
        var payload = new Dictionary<string, object>();
        foreach (var field in _fields)
        {
            if (field.Kind == RuleKind.ItemSearch)
            {
                var name = ItemSearchCombo.GetItemName((uint)_values[field.Name]);
                if (name != null)
                    payload[field.Name] = name;
                continue;
            }

            if (field.Kind == RuleKind.Text)
            {
                var raw = (string)_values[field.Name];
                payload[field.Name] = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(raw.ToLowerInvariant());
                continue;
            }

            payload[field.Name] = _values[field.Name];
        }

        return payload;
    }

    public Dictionary<string, object> SaveToPreset()
    {
        var preset = new Dictionary<string, object>();
        foreach (var field in _fields)
        {
            if (field.Kind == RuleKind.ItemSearch)
                preset[$"{field.Name}ItemId"] = (int)(uint)_values[field.Name];
            else
                preset[field.Name] = _values[field.Name];
        }

        return preset;
    }

    public void LoadFromPreset(Dictionary<string, object> values)
    {
        foreach (var field in _fields)
        {
            switch (field.Kind)
            {
                case RuleKind.Money:
                case RuleKind.Int:
                    _values[field.Name] = ClampInt(field, PresetInt(values, field.Name, (int)_values[field.Name]));
                    break;
                case RuleKind.Float:
                    var f = PresetFloat(values, field.Name, (float)_values[field.Name]);
                    _values[field.Name] = field.Min.HasValue ? ClampToMinF(f, (float)field.Min.Value) : f;
                    break;
                case RuleKind.Toggle:
                    _values[field.Name] = PresetBool(values, field.Name, (bool)_values[field.Name]);
                    break;
                case RuleKind.Text:
                case RuleKind.Combo:
                    _values[field.Name] = PresetString(values, field.Name, (string)_values[field.Name]);
                    break;
                case RuleKind.ItemSearch:
                    _values[field.Name] = (uint)PresetInt(values, $"{field.Name}ItemId", (int)(uint)_values[field.Name]);
                    break;
            }
        }
    }

    private bool DrawGrid(string id, bool drawToggles)
    {
        using var gridId = ImRaii.PushId(id);

        var weights = ColumnWeights();
        var changed = false;
        var next = NextField(-1, drawToggles);

        while (next < _fields.Count)
        {
            using var rowId = ImRaii.PushId(next);
            using var row = UiColumns.Begin("row", weights, 0f);

            for (var column = 0; column < weights.Length; column++)
            {
                if (column > 0)
                    row.Next();

                if (next >= _fields.Count)
                    continue;

                changed |= DrawField(_fields[next]);
                next = NextField(next, drawToggles);
            }
        }

        return changed;
    }

    private int NextField(int current, bool wantToggle)
    {
        for (var i = current + 1; i < _fields.Count; i++)
        {
            var isToggle = _fields[i].Kind == RuleKind.Toggle;
            if (isToggle == wantToggle)
                return i;
        }

        return _fields.Count;
    }

    private bool DrawField(RuleField field)
    {
        var before = _values[field.Name];

        switch (field.Kind)
        {
            case RuleKind.Money:
                DrawMoney(field);
                break;
            case RuleKind.Int:
                DrawInt(field);
                break;
            case RuleKind.Float:
                DrawFloat(field);
                break;
            case RuleKind.Toggle:
                DrawToggle(field);
                break;
            case RuleKind.Text:
                DrawText(field);
                break;
            case RuleKind.Combo:
                DrawCombo(field);
                break;
            case RuleKind.ItemSearch:
                DrawItemSearch(field);
                break;
        }

        return !Equals(before, _values[field.Name]);
    }

    private void DrawMoney(RuleField field)
    {
        var value = (int)_values[field.Name];
        UiAmountField.Draw(field.Name, field.Label, ref value);
        _values[field.Name] = ClampInt(field, value);
    }

    private void DrawInt(RuleField field)
    {
        var value = (int)_values[field.Name];
        UiNumberField.Draw(field.Name, field.Label, ref value, int.MinValue, int.MaxValue);
        _values[field.Name] = ClampInt(field, value);
    }

    private void DrawFloat(RuleField field)
    {
        var value = (float)_values[field.Name];
        UiNumberField.Draw(field.Name, field.Label, ref value, float.MinValue, float.MaxValue, OddsStep, OddsDecimals);
        _values[field.Name] = field.Min.HasValue ? ClampToMinF(value, (float)field.Min.Value) : value;
    }

    private void DrawToggle(RuleField field)
    {
        var value = (bool)_values[field.Name];
        UiCheckbox.Draw(field.Name, field.Label, ref value);
        _values[field.Name] = value;
    }

    private void DrawText(RuleField field)
    {
        var value = (string)_values[field.Name];
        UiTextField.Draw(field.Name, field.Label, ref value, field.TextMax);
        _values[field.Name] = value;
    }

    private void DrawCombo(RuleField field)
    {
        var current = (string)_values[field.Name];
        using var combo = UiCombo.Begin(field.Name, field.Label, current);
        if (!combo.Success || field.Options == null)
            return;

        foreach (var option in field.Options)
        {
            if (combo.Option(option, current == option))
                _values[field.Name] = option;
        }
    }

    private void DrawItemSearch(RuleField field)
    {
        var value = (uint)_values[field.Name];
        ItemSearchCombo.Draw(field.Name, field.Label, ref value);
        _values[field.Name] = value;
    }

    private static float[] ColumnWeights()
    {
        var available = ImGui.GetContentRegionAvail().X;
        var fieldWidth = MinimumFieldWidth * ImGuiHelpers.GlobalScale;
        var count = Math.Clamp((int)(available / fieldWidth), 1, MaximumColumns);
        return Weights[count - 1];
    }

    private static object InitialValue(RuleField field) => field.Kind switch
    {
        RuleKind.Money or RuleKind.Int => ToInt32(field.Default),
        RuleKind.Float => ToSingle(field.Default),
        RuleKind.Toggle => ToBoolean(field.Default),
        RuleKind.Text or RuleKind.Combo => field.Default as string
            ?? field.Default?.ToString()
            ?? string.Empty,
        RuleKind.ItemSearch => (uint)ToInt32(field.Default),
        _ => field.Default ?? 0
    };

    private static int ToInt32(object? value) => value switch
    {
        null => 0,
        int i => i,
        long l => (int)l,
        uint u => (int)u,
        float f => (int)f,
        double d => (int)d,
        decimal m => (int)m,
        string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
        JsonElement el when el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n) => n,
        JsonElement el when el.ValueKind == JsonValueKind.String
            && int.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
        _ => 0
    };

    private static float ToSingle(object? value) => value switch
    {
        null => 0f,
        float f => f,
        double d => (float)d,
        decimal m => (float)m,
        int i => i,
        long l => l,
        string s when float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) => f,
        JsonElement el when el.ValueKind == JsonValueKind.Number && el.TryGetSingle(out var f) => f,
        _ => 0f
    };

    private static bool ToBoolean(object? value) => value switch
    {
        null => false,
        bool b => b,
        int i => i != 0,
        long l => l != 0,
        string s => bool.TryParse(s, out var b) && b,
        JsonElement el when el.ValueKind == JsonValueKind.True => true,
        JsonElement el when el.ValueKind == JsonValueKind.False => false,
        _ => false
    };

    private static int ClampInt(RuleField field, int value)
    {
        if (field.Min.HasValue && field.Max.HasValue)
            return ClampToRange(value, (int)field.Min.Value, (int)field.Max.Value);
        return field.Min.HasValue ? ClampToMin(value, (int)field.Min.Value) : value;
    }

    private static int ClampToRange(int value, int min, int max) => Math.Clamp(value, min, max);

    private static int ClampToMin(int value, int min) => Math.Max(value, min);

    private static float ClampToMinF(float value, float min) => MathF.Max(value, min);

    private static int PresetInt(Dictionary<string, object> values, string key, int fallback)
    {
        if (!values.TryGetValue(key, out var raw))
            return fallback;

        return raw switch
        {
            JsonElement el when el.ValueKind == JsonValueKind.Number => el.GetInt32(),
            int i => i,
            long l => (int)l,
            double d => (int)d,
            _ => fallback
        };
    }

    private static float PresetFloat(Dictionary<string, object> values, string key, float fallback)
    {
        if (!values.TryGetValue(key, out var raw))
            return fallback;

        return raw switch
        {
            JsonElement el when el.ValueKind == JsonValueKind.Number => el.GetSingle(),
            float f => f,
            double d => (float)d,
            int i => i,
            _ => fallback
        };
    }

    private static bool PresetBool(Dictionary<string, object> values, string key, bool fallback)
    {
        if (!values.TryGetValue(key, out var raw))
            return fallback;

        return raw switch
        {
            JsonElement el when el.ValueKind == JsonValueKind.True => true,
            JsonElement el when el.ValueKind == JsonValueKind.False => false,
            bool b => b,
            _ => fallback
        };
    }

    private static string PresetString(Dictionary<string, object> values, string key, string fallback)
    {
        if (!values.TryGetValue(key, out var raw))
            return fallback;

        return raw switch
        {
            JsonElement el when el.ValueKind == JsonValueKind.String => el.GetString() ?? fallback,
            string s => s,
            _ => fallback
        };
    }
}
