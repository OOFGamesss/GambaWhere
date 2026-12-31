using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class HostGambaTab
{
    private const string ImportDialog = "importPreset";
    private const int LongestPresetName = 64;
    private const int LongestImportName = 30;
    private const int LongestImportKey = 4096;

    private string _newPresetNameBuffer = string.Empty;
    private bool _showAddPresetInput;
    private bool _showRenamePresetInput;
    private string _renameBuffer = string.Empty;

    private string _saveNotificationName = string.Empty;
    private DateTime _saveNotificationUntil;

    private string _clipboardNotificationName = string.Empty;
    private DateTime _clipboardNotificationUntil;

    private string _importNameBuffer = string.Empty;
    private string _importKeyBuffer = string.Empty;
    private string _importError = string.Empty;

    private void DrawPresetsCard()
    {
        using var card = UiCard.Begin("presets", CardStyle.Panel, "Presets", stretch: true);
        if (!card.Success)
            return;

        var gameType = GameTypes[_form.SelectedGameIndex];
        var presets = GetOrInitPresets(gameType);
        if (presets.Count == 0)
            return;

        DrawPresetPicker(presets);

        if (_showAddPresetInput)
            DrawAddPresetInput(presets);

        if (_showRenamePresetInput)
            DrawRenamePresetInput(presets);

        DrawPresetNotifications();

        using (card.BeginFooter())
            DrawPresetTransfer(presets);

        DrawImportPresetDialog(presets);
    }

    private void DrawPresetPicker(List<GamePreset> presets)
    {
        using var columns = UiColumns.Begin("presetPicker", [1f, 0f], 0f);
        DrawPresetField(presets);
        columns.NextBelowLabel();
        DrawPresetActions(presets);
    }

    private void DrawPresetField(List<GamePreset> presets)
    {
        var selectedIndex = _form.SelectedPresetIndex;
        var selectedName = selectedIndex < presets.Count ? presets[selectedIndex].Name : string.Empty;

        using var combo = UiCombo.Begin("preset", "Preset", selectedName);
        if (!combo.Success)
            return;

        for (var i = 0; i < presets.Count; i++)
        {
            using var id = ImRaii.PushId(i);
            var isSelected = i == selectedIndex;
            if (!combo.Option(presets[i].Name, isSelected) || isSelected)
                continue;

            _form.SelectedPresetIndex = i;
            LoadSelectedPreset();
        }
    }

    private void DrawPresetActions(List<GamePreset> presets)
    {
        if (UiIconButton.Draw("save", FontAwesomeIcon.Save, "Save", Variant.Positive))
            SaveCurrentPreset(presets);

        ImGui.SameLine();
        if (UiIconButton.Draw("add", FontAwesomeIcon.Plus, "Add", Variant.Positive))
            ToggleAddPresetInput();

        ImGui.SameLine();
        if (UiIconButton.Draw("rename", FontAwesomeIcon.Pen, "Rename"))
            ToggleRenamePresetInput(presets);

        if (presets.Count <= 1)
            return;

        ImGui.SameLine();
        if (UiGuardedButton.DrawIcon("delete", FontAwesomeIcon.TrashAlt, "Delete"))
            DeleteCurrentPreset(presets);
    }

    private void ToggleAddPresetInput()
    {
        _showAddPresetInput = !_showAddPresetInput;
        _showRenamePresetInput = false;
        _newPresetNameBuffer = string.Empty;
    }

    private void ToggleRenamePresetInput(List<GamePreset> presets)
    {
        _showRenamePresetInput = !_showRenamePresetInput;
        _showAddPresetInput = false;
        _renameBuffer = presets[_form.SelectedPresetIndex].Name;
    }

    private void DrawAddPresetInput(List<GamePreset> presets)
    {
        if (!DrawPresetNameInput("addPreset", "New preset name", ref _newPresetNameBuffer))
            return;

        var preset = new GamePreset
        {
            Name = _newPresetNameBuffer.Trim(),
            RuleValues = _form.RuleConfig?.SaveToPreset() ?? new()
        };
        presets.Add(preset);
        _form.SelectedPresetIndex = presets.Count - 1;
        _config.Save();
        _showAddPresetInput = false;
    }

    private void DrawRenamePresetInput(List<GamePreset> presets)
    {
        if (!DrawPresetNameInput("renamePreset", "Rename preset", ref _renameBuffer))
            return;

        presets[_form.SelectedPresetIndex].Name = _renameBuffer.Trim();
        _config.Save();
        _showRenamePresetInput = false;
    }

    private void DrawPresetNotifications()
    {
        if (DateTime.UtcNow < _saveNotificationUntil)
            UiNotice.Draw($"{_saveNotificationName} saved!", Tone.Success);

        if (DateTime.UtcNow < _clipboardNotificationUntil)
            UiNotice.Draw($"{_clipboardNotificationName} copied to clipboard!", Tone.Success);
    }

    private void DrawPresetTransfer(List<GamePreset> presets)
    {
        if (UiButton.Draw("import", FontAwesomeIcon.FileImport, "Import", Variant.Secondary))
            OpenImportDialog();

        UiWrap.BeforeButton(FontAwesomeIcon.Copy, "Export");
        if (UiButton.Draw("export", FontAwesomeIcon.Copy, "Export", Variant.Secondary))
            ExportCurrentPreset(presets);
    }

    private void OpenImportDialog()
    {
        _importNameBuffer = string.Empty;
        _importKeyBuffer = string.Empty;
        _importError = string.Empty;
        UiDialog.Open(ImportDialog);
    }

    private void DrawImportPresetDialog(List<GamePreset> presets)
    {
        using var dialog = UiDialog.Begin(ImportDialog, "Import a Preset");
        if (!dialog.Success)
            return;

        UiTextField.Draw("importName", "Preset Name", ref _importNameBuffer, LongestImportName);
        UiTextField.Draw("importKey", "Import Key", ref _importKeyBuffer, LongestImportKey);

        if (!string.IsNullOrEmpty(_importError))
            UiNotice.Draw(_importError, Tone.Error);

        var isIncomplete = string.IsNullOrWhiteSpace(_importNameBuffer) || string.IsNullOrWhiteSpace(_importKeyBuffer);
        using var disabled = ImRaii.Disabled(isIncomplete);
        if (UiButton.Draw("confirmImport", FontAwesomeIcon.FileImport, "Import", size: ButtonSize.Large, fill: true))
            TryImportPreset(presets);
    }

    private void TryImportPreset(List<GamePreset> presets)
    {
        var name = _importNameBuffer.Trim();
        if (presets.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            _importError = "A preset with that name already exists.";
            return;
        }

        if (!TryDecodePreset(_importKeyBuffer.Trim(), out var ruleValues, out var description))
        {
            _importError = "Invalid import key.";
            return;
        }

        var preset = new GamePreset { Name = name, RuleValues = ruleValues, Description = description };
        presets.Add(preset);
        _form.SelectedPresetIndex = presets.Count - 1;
        _config.Save();
        LoadSelectedPreset();
        ImGui.CloseCurrentPopup();
    }

    private void ExportCurrentPreset(List<GamePreset> presets)
    {
        if (_form.SelectedPresetIndex < 0 || _form.SelectedPresetIndex >= presets.Count)
            return;

        var preset = presets[_form.SelectedPresetIndex];
        var key = EncodePreset(preset.RuleValues, preset.Description);
        ImGui.SetClipboardText(key);
        _clipboardNotificationName = preset.Name;
        _clipboardNotificationUntil = DateTime.UtcNow.AddSeconds(3);
    }

    private void SaveCurrentPreset(List<GamePreset> presets)
    {
        if (_form.SelectedPresetIndex < 0 || _form.SelectedPresetIndex >= presets.Count)
            return;

        var preset = presets[_form.SelectedPresetIndex];
        preset.RuleValues = _form.RuleConfig?.SaveToPreset() ?? new();
        preset.Description = _form.Description;
        _config.Save();

        _saveNotificationName = preset.Name;
        _saveNotificationUntil = DateTime.UtcNow.AddSeconds(3);
    }

    private void DeleteCurrentPreset(List<GamePreset> presets)
    {
        if (presets.Count <= 1)
            return;

        presets.RemoveAt(_form.SelectedPresetIndex);
        _form.SelectedPresetIndex = Math.Max(0, _form.SelectedPresetIndex - 1);
        _config.Save();
        LoadSelectedPreset();
    }

    private void LoadSelectedPreset()
    {
        var gameType = GameTypes[_form.SelectedGameIndex];
        var presets = GetOrInitPresets(gameType);

        if (_form.SelectedPresetIndex < 0 || _form.SelectedPresetIndex >= presets.Count)
            return;

        var preset = presets[_form.SelectedPresetIndex];
        _form.RuleConfig?.LoadFromPreset(preset.RuleValues);
        _form.Description = preset.Description;
    }

    private List<GamePreset> GetOrInitPresets(string gameType)
    {
        if (!_config.Presets.TryGetValue(gameType, out var list) || list.Count == 0)
        {
            _config.EnsureDefaultPresets();
            _config.Save();
            list = _config.Presets[gameType];
        }
        return list;
    }

    private static bool DrawPresetNameInput(string id, string label, ref string name)
    {
        using var columns = UiColumns.Begin(id, [1f, 0f], 0f);
        UiTextField.Draw("name", label, ref name, LongestPresetName);

        columns.NextBelowLabel();
        using var disabled = ImRaii.Disabled(string.IsNullOrWhiteSpace(name));
        return UiButton.Draw("confirm", FontAwesomeIcon.Check, "Confirm", Variant.Positive);
    }

    private static string EncodePreset(Dictionary<string, object> ruleValues, string description)
    {
        var payload = JsonSerializer.Serialize(new { r = ruleValues, d = description });
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
    }

    private static bool TryDecodePreset(string key, out Dictionary<string, object> ruleValues, out string description)
    {
        ruleValues = new();
        description = string.Empty;
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(key.Trim()));
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            description = root.TryGetProperty("d", out var d) ? d.GetString() ?? string.Empty : string.Empty;
            if (root.TryGetProperty("r", out var r) && r.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in r.EnumerateObject())
                    ruleValues[prop.Name] = prop.Value.Clone();
            }
            return true;
        }
        catch
        {
            return false;
        }
    }
}
