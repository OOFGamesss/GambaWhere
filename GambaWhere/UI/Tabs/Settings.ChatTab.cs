using System;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Client.UI;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class SettingsTab
{
    private static readonly string[] SoundEffectOptions = BuildSoundEffectOptions();

    public void DrawChatSection()
    {
        using var columns = UiColumns.Begin("chat", [1f, 1f]);
        DrawCompanionPluginDetection();
        columns.Next();
        DrawAlertOptions();
    }

    private void DrawCompanionPluginDetection()
    {
        using var card = UiCard.Begin("companion", CardStyle.Panel, "Companion Plugin Detection", stretch: true);
        if (!card.Success)
            return;

        var enabled = _config.AutoSessionDetection;
        const string tooltip =
            "When a supported companion plugin opens (e.g. Chocobo Racing), a chat message will appear reminding you to start a session, " +
            "with a clickable link that opens Gamba Where and pre-selects the correct game type for you.";
        if (!UiCheckbox.Draw("enabled", "Remind to start a session on companion plugin open", ref enabled, tooltip))
            return;

        _config.AutoSessionDetection = enabled;
        _config.Save();
    }

    private void DrawAlertOptions()
    {
        using var card = UiCard.Begin("alerts", CardStyle.Panel, "Alerts", stretch: true);
        if (!card.Success)
            return;

        var toastEnabled = _config.AlertToastEnabled;
        if (UiCheckbox.Draw("toast", "Show popup notification when an alert fires", ref toastEnabled))
        {
            _config.AlertToastEnabled = toastEnabled;
            _config.Save();
        }

        var soundEnabled = _config.AlertSoundEnabled;
        if (UiCheckbox.Draw("sound", "Play sound effect when an alert fires", ref soundEnabled))
        {
            _config.AlertSoundEnabled = soundEnabled;
            _config.Save();
        }

        DrawSoundPicker();

        var pauseInDuty = _config.AlertPauseInDuty;
        if (UiCheckbox.Draw("duty", "Silence alerts while in a duty", ref pauseInDuty))
        {
            _config.AlertPauseInDuty = pauseInDuty;
            _config.Save();
        }
    }

    private void DrawSoundPicker()
    {
        using var disabled = ImRaii.Disabled(!_config.AlertSoundEnabled);
        using var columns = UiColumns.Begin("soundPicker", [1f, 0f], 0f);

        var selected = Math.Clamp(_config.AlertSoundEffectId - 1, 0, SoundEffectOptions.Length - 1);
        using (var combo = UiCombo.Begin("effect", "Sound", SoundEffectOptions[selected]))
        {
            if (combo.Success)
                DrawSoundOptions(combo, selected);
        }

        columns.NextBelowLabel();
        if (UiButton.Draw("test", FontAwesomeIcon.VolumeUp, "Test", Variant.Secondary))
            PlaySoundEffect(Math.Clamp(_config.AlertSoundEffectId, 1, SoundEffectOptions.Length));
    }

    private void DrawSoundOptions(UiCombo.Scope combo, int selected)
    {
        for (var i = 0; i < SoundEffectOptions.Length; i++)
        {
            if (!combo.Option(SoundEffectOptions[i], i == selected))
                continue;

            _config.AlertSoundEffectId = i + 1;
            _config.Save();
        }
    }

    private void PlaySoundEffect(int id)
    {
        try
        {
            UIGlobals.PlayChatSoundEffect((uint)id);
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "PlayChatSoundEffect failed for SE {Id}", id);
        }
    }

    private static string[] BuildSoundEffectOptions()
    {
        var arr = new string[16];
        for (var i = 0; i < 16; i++)
            arr[i] = $"SE {i + 1}";
        return arr;
    }
}
