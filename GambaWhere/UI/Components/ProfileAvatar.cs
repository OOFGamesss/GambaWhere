using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using GambaWhere.Services;
using PluginUI.Components;

namespace GambaWhere.UI.Components;

internal static class ProfileAvatar
{
    private const string PlaceholderImage = "Icons/profileplaceholder.png";
    private const int GlowSegments = 48;
    private const float BorderOverhang = 0.08f;

    internal static void Draw(ImageService images, string? imageUrl, float diameter, string? borderStyle, bool booster)
    {
        var picture = string.IsNullOrWhiteSpace(imageUrl) ? null : images.GetFromUrl(imageUrl);
        Draw(images, picture, diameter, borderStyle, booster);
    }

    internal static void Draw(ImageService images, IDalamudTextureWrap? picture, float diameter, string? borderStyle, bool booster)
    {
        UiCircleImage.Draw(picture ?? images.GetBundled(PlaceholderImage), diameter);

        var borderPath = AvatarBorder.ImagePath(borderStyle, booster);
        if (borderPath == null)
            return;

        var border = images.GetBundled(borderPath);
        if (border == null)
            return;

        var glow = AvatarBorder.Glow(borderStyle);
        if (glow.HasValue)
            DrawGlow(glow.Value);

        UiCircleImage.DrawBorder(border);
    }

    internal static void DrawInCard(ImageService images, string? imageUrl, float diameter, string? borderStyle, bool booster)
    {
        ReserveBorderRoom(diameter);
        Draw(images, imageUrl, diameter, borderStyle, booster);
    }

    internal static void DrawInCard(ImageService images, IDalamudTextureWrap? picture, float diameter, string? borderStyle, bool booster)
    {
        ReserveBorderRoom(diameter);
        Draw(images, picture, diameter, borderStyle, booster);
    }

    private static void ReserveBorderRoom(float diameter)
    {
        var room = diameter * BorderOverhang * ImGuiHelpers.GlobalScale;
        ImGui.SetCursorPos(ImGui.GetCursorPos() + new Vector2(room));
    }

    private static void DrawGlow(AvatarGlow glow)
    {
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var diameter = max.X - min.X;
        var centre = (min + max) * 0.5f;
        var radius = diameter * glow.Radius;
        var outerColour = ImGui.GetColorU32(glow.Colour with { W = glow.OuterAlpha });
        var innerColour = ImGui.GetColorU32(glow.Colour with { W = glow.InnerAlpha });

        var drawList = ImGui.GetWindowDrawList();
        drawList.AddCircle(centre, radius, outerColour, GlowSegments, diameter * glow.OuterWidth);
        drawList.AddCircle(centre, radius, innerColour, GlowSegments, diameter * glow.InnerWidth);
    }
}
