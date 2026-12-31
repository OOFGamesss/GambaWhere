using Dalamud.Interface;
using PluginUI.Components;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class SettingsTab
{
    public void DrawOtherSection() => DrawImageCacheSettings();

    private void DrawImageCacheSettings()
    {
        using var card = UiCard.Begin("imageCache", CardStyle.Panel, "Image Cache");
        if (!card.Success)
            return;

        var count = _imageService.GetCachedImageCount();
        UiText.Draw($"Cached images stored: {count}");

        if (UiButton.Draw("clear", FontAwesomeIcon.Trash, "Clear Image Cache", Variant.Danger))
            _imageService.ClearCache();
    }
}
