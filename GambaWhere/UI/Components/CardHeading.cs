using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Theme;

namespace GambaWhere.UI.Components;

internal static class CardHeading
{
    private const float LineGap = 2f;

    internal static bool DrawBesidePicture(string title, string subtitle, string tooltip = "")
    {
        var pictureMin = ImGui.GetItemRectMin();
        var pictureMax = ImGui.GetItemRectMax();
        var textLeft = pictureMax.X + ImGui.GetStyle().ItemSpacing.X;
        DrawText(title, subtitle, textLeft, pictureMin.Y, pictureMax.Y);

        var textMax = ImGui.GetItemRectMax();
        var max = new Vector2(textMax.X, MathF.Max(textMax.Y, pictureMax.Y));
        var size = max - pictureMin;
        ImGui.SetCursorScreenPos(pictureMin);
        if (tooltip.Length == 0)
        {
            ImGui.Dummy(size);
            return false;
        }

        var clicked = ImGui.InvisibleButton("##heading", size);
        if (ImGui.IsItemHovered())
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        UiTooltip.ForLastItem(tooltip);
        return clicked;
    }

    private static void DrawText(string title, string subtitle, float textLeft, float pictureTop, float pictureBottom)
    {
        var gap = LineGap * ImGuiHelpers.GlobalScale;
        var height = MeasureHeight(subtitle, gap);
        var top = pictureTop + MathF.Max((pictureBottom - pictureTop - height) * 0.5f, 0f);
        ImGui.SetCursorScreenPos(new Vector2(textLeft, top));

        using var group = ImRaii.Group();
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, gap));
        UiText.DrawFitted(title, Tone.Accent);
        if (subtitle.Length > 0)
            UiText.DrawFitted(subtitle, Tone.Muted, TextSize.Small);
    }

    private static float MeasureHeight(string subtitle, float gap)
    {
        var titleHeight = ImGui.GetTextLineHeight();
        if (subtitle.Length == 0)
            return titleHeight;

        using var font = UiFonts.Push(TextSize.Small);
        return titleHeight + gap + ImGui.GetTextLineHeight();
    }
}
