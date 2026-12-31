using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using GambaWhere.Services;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Components;

internal static class DiscordLink
{
    private const string LogoImage = "Icons/discordlogo.png";

    internal static void Draw(ImageService images, string label, string url, string openTooltip, string copyTooltip)
    {
        var logo = images.GetBundledTexture(LogoImage);
        if (UiButton.Draw("open", logo, label, Variant.Primary, tooltip: $"{openTooltip}\n{url}"))
            OpenBrowser.TryOpen(url);

        UiWrap.BeforeIconButton();
        if (UiIconButton.Draw("copy", FontAwesomeIcon.Copy, copyTooltip))
            ImGui.SetClipboardText(url);
    }
}
