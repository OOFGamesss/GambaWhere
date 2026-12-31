using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class SettingsTab
{
    private const int BoosterKeyBufferLength = 256;
    private const string OofGamesDiscordUrl = "https://discord.gg/vM6ff4h5Ym";

    private string _boosterKeyDraft = string.Empty;
    private bool _boosterDraftLoaded;

    public void DrawBoosterSection()
    {
        if (!_boosterDraftLoaded)
        {
            _boosterKeyDraft = _config.BoosterKey ?? string.Empty;
            _boosterDraftLoaded = true;
        }

        using (var columns = UiColumns.Begin("discord", [1f, 1f]))
        {
            DrawJoinSection();
            columns.Next();
            DrawBoosterCommands();
        }

        DrawSetupGuide();
        DrawBoosterKeyEntry();
    }

    private void DrawJoinSection()
    {
        using var card = UiCard.Begin("join", CardStyle.Panel, "Join Discord", stretch: true);
        if (!card.Success)
            return;

        UiText.Draw(
            "Boost the OOF Games Discord server to unlock booster borders and card effects for your events "
                + "(including holographic foil and Hearts). Join the server, boost it, then claim your personal "
                + "key in the booster channel.");

        using var footer = card.BeginFooter();
        DiscordLink.Draw(
            _imageService,
            "Join Discord",
            OofGamesDiscordUrl,
            "Open the OOF Games Discord in your browser:",
            "Copy the Discord invite link to the clipboard.");
    }

    private void DrawBoosterKeyEntry()
    {
        using var card = UiCard.Begin("key", CardStyle.Panel, "Booster Key");
        if (!card.Success)
            return;

        using (var columns = UiColumns.Begin("entry", [1f, 0f], 0f))
        {
            UiTextField.Draw("value", "Your key", ref _boosterKeyDraft, BoosterKeyBufferLength, "GWB-xxxxxxxxxxxxxxxx");
            if (ImGui.IsItemDeactivatedAfterEdit())
                CommitBoosterKey();

            columns.NextBelowLabel();
            if (UiButton.Draw("clear", FontAwesomeIcon.Trash, "Clear", Variant.Danger, tooltip: "Clear the saved booster key from this plugin."))
            {
                _boosterKeyDraft = string.Empty;
                CommitBoosterKey();
            }
        }

        if (!string.IsNullOrWhiteSpace(_config.BoosterKey))
            UiNotice.Draw("Key saved. Please head to the Profiles tab and choose a booster border and card effect.", Tone.Success);

        UiNotice.Draw(
            "Do not share your booster key with anyone. Shared keys are automatically disabled by the bot. "
                + "There is zero tolerance for key sharing. It is up to a moderator to re-enable the key.",
            Tone.Warning);
    }

    private void CommitBoosterKey()
    {
        var trimmed = _boosterKeyDraft.Trim();
        _boosterKeyDraft = trimmed;
        _config.BoosterKey = string.IsNullOrEmpty(trimmed) ? null : trimmed;
        _config.Save();
    }

    private static void DrawBoosterCommands()
    {
        using var card = UiCard.Begin("commands", CardStyle.Panel, "Discord commands", stretch: true);
        if (!card.Success)
            return;

        UiText.Draw("Slash commands are used inside Discord in the booster channel.");
        UiKeyRow.Draw(
            "/booster",
            "Claims your personal booster key. Only you can see the reply. You must be boosting the server.");
    }

    private static void DrawSetupGuide()
    {
        using var card = UiCard.Begin("guide", CardStyle.Panel, "Booster Key Guide");
        if (!card.Success)
            return;

        UiNumberedStep.Draw(1, "Join the OOF Games Discord and boost the server.");
        UiNumberedStep.Draw(2, "Open the booster channel and run /booster.");
        UiNumberedStep.Draw(3, "The bot replies with your personal booster key (only you can see it).");
        UiNumberedStep.Draw(4, "Paste that key into the box below. It is sent with your events automatically.");
        UiNumberedStep.Draw(5, "In Profiles, choose from the booster borders and card effects once your key is saved.");
    }
}
