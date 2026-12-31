using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using GambaWhere.Services;
using PluginUI.Components;
using PluginUI.Theme;

namespace GambaWhere.UI.Components;

internal static class DiscordPreview
{
    private const string PreviewImage = "Screenshots/discordwebhookexamplev2.png";
    private const float MaximumWidth = 480f;

    internal static void Draw(ImageService images, bool stretch = false)
    {
        using var card = UiCard.Begin("discordPreview", CardStyle.Panel, "Discord preview example", stretch: stretch);
        if (!card.Success)
            return;

        var picture = images.GetBundled(PreviewImage);
        if (picture == null)
        {
            UiText.Draw("Preview image is still loading; switch away and back if it does not appear.", Tone.Muted);
            return;
        }

        if (picture.Width <= 0 || picture.Height <= 0)
        {
            UiText.Draw("Preview image has no usable size.", Tone.Muted);
            return;
        }

        var available = ImGui.GetContentRegionAvail().X / ImGuiHelpers.GlobalScale;
        var width = MathF.Min(available, MaximumWidth);
        var height = width * picture.Height / picture.Width;
        UiImage.Draw(picture, new Vector2(width, height));
    }
}
