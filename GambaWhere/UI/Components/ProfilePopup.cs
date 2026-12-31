using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using GambaWhere.Services;
using GambaWhere.UI.CardEffects;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Theme;

namespace GambaWhere.UI.Components;

internal static class ProfilePopup
{
    private const float AvatarSize = 104f;
    private const float AvatarBorderRoom = 8f;
    private const int PreviewBioLines = 2;

    public static void Draw(string popupId, ref bool openRequested, ImageService images, Data? data)
    {
        if (openRequested)
        {
            EffectDialog.Open(popupId);
            openRequested = false;
        }

        var effect = EffectFor(data);
        var seedText = data?.DisplayName ?? string.Empty;
        using var dialog = EffectDialog.BeginWithFill(popupId, effect, seedText, images);
        if (!dialog.Success)
            return;

        if (data == null)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        var hasPicture = !string.IsNullOrWhiteSpace(data.ProfileImageUrl);
        var picture = hasPicture ? images.GetFromUrl(data.ProfileImageUrl!) : null;
        DrawContents(images, data, picture, false);
    }

    public static void DrawInlinePreview(ImageService images, Data data, IDalamudTextureWrap? picture)
    {
        using var card = EffectCard.Begin("profilePreview", EffectFor(data), data.DisplayName, images);
        if (card.Success)
            DrawContents(images, data, picture, true);
    }

    private static void DrawContents(ImageService images, Data data, IDalamudTextureWrap? picture, bool shortenBio)
    {
        ImGuiHelpers.ScaledDummy(AvatarBorderRoom);
        Centre(AvatarSize * ImGuiHelpers.GlobalScale);
        ProfileAvatar.Draw(images, picture, AvatarSize, data.BorderStyle, data.Booster);
        ImGuiHelpers.ScaledDummy(AvatarBorderRoom);

        var displayName = string.IsNullOrWhiteSpace(data.DisplayName) ? "(no name)" : data.DisplayName;
        DrawCentredText(displayName, Tone.Accent, TextSize.Heading);
        if (data.Booster)
            DrawCentredText("Booster", Tone.Highlight, TextSize.Small);

        UiDivider.Draw();
        DrawBio(data.Bio, shortenBio);
        DrawPreferredGames(data.PreferredGames);
    }

    private static void DrawBio(string? bio, bool shorten)
    {
        UiText.Draw("Bio", Tone.Muted, TextSize.Small);
        if (string.IsNullOrWhiteSpace(bio))
        {
            UiText.Draw("No bio provided.", Tone.Disabled);
            return;
        }

        var width = ImGui.GetContentRegionAvail().X;
        var text = shorten ? TextTruncate.ToLines(bio, width, PreviewBioLines) : bio;
        UiText.Draw(text);
    }

    private static void DrawPreferredGames(List<string> games)
    {
        UiText.Draw("Preferred Games", Tone.Muted, TextSize.Small);
        if (games.Count == 0)
        {
            UiText.Draw("None listed.", Tone.Disabled);
            return;
        }

        GamePill.DrawList(games, ImGui.GetContentRegionAvail().X);
    }

    private static void DrawCentredText(string text, Tone tone, TextSize size)
    {
        using (UiFonts.Push(size))
            Centre(ImGui.CalcTextSize(text).X);

        UiText.DrawFitted(text, tone, size);
    }

    private static void Centre(float width)
    {
        var spare = ImGui.GetContentRegionAvail().X - width;
        if (spare > 0f)
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (spare * 0.5f));
    }

    private static CardEffectType EffectFor(Data? data)
    {
        if (data == null)
            return CardEffectType.None;

        return CardEffectResolver.Resolve(data.CardEffectStyle, data.Booster);
    }

    public sealed class Data
    {
        public string DisplayName = string.Empty;
        public string? ProfileImageUrl;
        public string? Bio;
        public List<string> PreferredGames = new();
        public bool Booster;
        public string? BorderStyle;
        public string? CardEffectStyle;
    }
}
