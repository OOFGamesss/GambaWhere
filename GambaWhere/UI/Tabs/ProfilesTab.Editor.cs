using System;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class ProfilesTab
{
    private const int NameMaxLength = 64;

    private void DrawEditor(GambaProfile draft)
    {
        using (var columns = UiColumns.Begin("editor", [3f, 2f]))
        {
            DrawDetails(draft);
            DrawDecorations(draft);
            columns.Next();
            DrawPreview(draft);
        }

        if (!string.IsNullOrEmpty(_editError))
            UiNotice.Draw(_editError, Tone.Error);

        DrawEditorButtons();
    }

    private void DrawDetails(GambaProfile draft)
    {
        var title = _isNew ? "New Profile" : "Edit Profile";
        using var card = UiCard.Begin("details", CardStyle.Panel, title);
        if (!card.Success)
            return;

        var name = draft.Name;
        if (UiTextField.Draw("name", "Profile Name", ref name, NameMaxLength))
            draft.Name = name;

        DrawPicture(draft);
        DrawBio(draft);
        DrawGames();
    }

    private void DrawPicture(GambaProfile draft)
    {
        UiText.Draw("Picture", Tone.Muted, TextSize.Small);

        var chooseLabel = HasPicture(draft) ? "Change Picture" : "Choose Picture";
        if (UiButton.Draw("choosePicture", FontAwesomeIcon.FolderOpen, chooseLabel, Variant.Secondary))
            OpenPicturePicker();

        if (CanReCrop(draft))
        {
            UiWrap.BeforeButton(FontAwesomeIcon.Crop, "Adjust Crop");
            if (UiButton.Draw("adjustCrop", FontAwesomeIcon.Crop, "Adjust Crop", Variant.Secondary))
                OpenCropEditor(draft);
        }

        UiText.Draw("PNG or JPG, max 5 MB.", Tone.Muted, TextSize.Small);
        if (_pendingImageError != null)
            UiNotice.Draw(_pendingImageError, Tone.Error);
    }

    private void DrawGames()
    {
        UiText.Draw("Preferred Games", Tone.Muted, TextSize.Small);
        if (GamePill.DrawSelector(PreferredGameOptions, _draftGames, ImGui.GetContentRegionAvail().X, "editor"))
            RefreshPreviewGames();
    }

    private void DrawDecorations(GambaProfile draft)
    {
        using var card = UiCard.Begin("decorations", CardStyle.Panel, "Decorations");
        if (!card.Success)
            return;

        var hasKey = !string.IsNullOrWhiteSpace(_config.BoosterKey);
        using var columns = UiColumns.Begin("decorationFields", [1f, 1f], 0f);
        draft.BorderStyle = DrawDecorationCombo("border", "Profile Border", draft.BorderStyle, hasKey);
        columns.Next();
        draft.CardEffectStyle = DrawDecorationCombo("cardEffect", "Card Effect", draft.CardEffectStyle, hasKey);
    }

    private void DrawPreview(GambaProfile draft)
    {
        using var card = UiCard.Begin("preview", CardStyle.Panel, "Preview");
        if (!card.Success)
            return;

        _preview.DisplayName = FormatCharacterName(_playerInfo.GetCharacterName());
        _preview.Bio = draft.Bio;
        _preview.Booster = draft.Booster;
        _preview.BorderStyle = draft.BorderStyle;
        _preview.CardEffectStyle = draft.CardEffectStyle;
        ProfilePopup.DrawInlinePreview(_imageService, _preview, ResolveDraftTexture(draft));
    }

    private void DrawEditorButtons()
    {
        using var columns = UiColumns.Begin("editorButtons", [0f, 0f], 0f);
        using (ImRaii.Disabled(!CanSaveDraft()))
        {
            if (UiButton.Draw("save", FontAwesomeIcon.Save, "Save", Variant.Primary, ButtonSize.Large))
                SaveDraft();
        }

        columns.Next();
        if (UiButton.Draw("cancel", FontAwesomeIcon.Times, "Cancel", Variant.Danger, ButtonSize.Large))
            CancelEdit();
    }

    private IDalamudTextureWrap? ResolveDraftTexture(GambaProfile draft)
    {
        if (_pendingPreviewPath != null)
            return _imageService.GetFromPath(_pendingPreviewPath);

        var path = _imageService.GetProfileImagePath(draft.ImageFileName);
        return path != null ? _imageService.GetFromPath(path) : null;
    }

    private void RefreshPreviewGames() =>
        _preview.PreferredGames = PreferredGameOptions.Where(_draftGames.Contains).ToList();

    private static void DrawBio(GambaProfile draft)
    {
        var bio = draft.Bio;
        if (UiTextField.DrawMultiline("bio", "Bio", ref bio, GambaProfile.BioMaxLength))
            draft.Bio = ClampLines(bio, MaxBioLines);

        var count = draft.Bio.Length;
        var tone = count >= GambaProfile.BioMaxLength ? Tone.Error : Tone.Muted;
        UiText.Draw($"{count} / {GambaProfile.BioMaxLength}", tone, TextSize.Small);
    }

    private static string DrawDecorationCombo(string id, string label, string value, bool hasKey)
    {
        var selectedIndex = Math.Max(Array.IndexOf(DecorationValues, value), 0);
        var chosen = value;

        using var combo = UiCombo.Begin(id, label, DecorationLabels[selectedIndex]);
        if (!combo.Success)
            return chosen;

        for (var i = 0; i < DecorationValues.Length; i++)
        {
            var needsKey = Array.IndexOf(BoosterLockedValues, DecorationValues[i]) >= 0;
            using var disabled = ImRaii.Disabled(needsKey && !hasKey);
            if (combo.Option(DecorationLabels[i], i == selectedIndex))
                chosen = DecorationValues[i];
        }

        return chosen;
    }

    private static string ClampLines(string text, int maxLines)
    {
        var parts = text.Split('\n');
        return parts.Length <= maxLines ? text : string.Join("\n", parts.Take(maxLines));
    }

    private static string FormatCharacterName(string? raw)
    {
        if (raw == null) return "(not logged in)";
        var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $"{string.Join(' ', parts[..^1])}@{parts[^1]}" : raw;
    }
}
