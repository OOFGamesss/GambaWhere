using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using PluginUI.Fonts;

namespace GambaWhere.UI.Components;

public static class GamePill
{
    private const float SidePadding = 10f;
    private const float VerticalPadding = 4f;
    private const float Gap = 6f;
    private const float OutlineSize = 1f;
    private const float QuietOpacity = 0.35f;
    private const float StrongOpacity = 0.8f;
    private const float DisabledOpacity = 0.4f;

    public static Vector2 CalcSize(string game, bool withCheckbox = false)
    {
        using var font = UiFonts.Push(TextSize.Small);

        var scale = ImGuiHelpers.GlobalScale;
        var textSize = ImGui.CalcTextSize(game);
        var width = textSize.X + (SidePadding * 2f * scale);
        if (withCheckbox)
            width += textSize.Y + (Gap * scale);

        return new Vector2(width, textSize.Y + (VerticalPadding * 2f * scale));
    }

    public static void Draw(string game)
    {
        var size = CalcSize(game);
        ImGui.Dummy(size);
        Paint(ImGui.GetItemRectMin(), size, game, true, false);
    }

    public static bool DrawToggle(string game, bool selected, string idSuffix = "")
    {
        using var id = ImRaii.PushId(idSuffix);

        var size = CalcSize(game, true);
        var clicked = ImGui.InvisibleButton(game, size);
        if (ImGui.IsItemHovered())
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        Paint(ImGui.GetItemRectMin(), size, game, selected, true);
        return clicked;
    }

    public static void DrawList(IReadOnlyList<string> games, float wrapWidth)
    {
        var right = ImGui.GetCursorScreenPos().X + wrapWidth;

        for (var i = 0; i < games.Count; i++)
        {
            if (i > 0)
                ContinueLine(CalcSize(games[i]).X, right);

            Draw(games[i]);
        }
    }

    public static bool DrawSelector(IReadOnlyList<string> options, HashSet<string> selected, float wrapWidth, string idSuffix = "", bool enabled = true)
    {
        using var disabled = ImRaii.Disabled(!enabled);
        using var fade = ImRaii.PushStyle(ImGuiStyleVar.Alpha, DisabledOpacity, !enabled);

        var right = ImGui.GetCursorScreenPos().X + wrapWidth;
        var changed = false;

        for (var i = 0; i < options.Count; i++)
        {
            if (i > 0)
                ContinueLine(CalcSize(options[i], true).X, right);

            var isSelected = selected.Contains(options[i]);
            if (!DrawToggle(options[i], isSelected, idSuffix))
                continue;

            changed = true;
            if (isSelected)
                selected.Remove(options[i]);
            else
                selected.Add(options[i]);
        }

        return changed;
    }

    private static void ContinueLine(float width, float right)
    {
        var gap = Gap * ImGuiHelpers.GlobalScale;
        var nextRight = ImGui.GetItemRectMax().X + gap + width;
        if (nextRight <= right)
        {
            ImGui.SameLine(0f, gap);
            return;
        }

        var spacing = ImGui.GetStyle().ItemSpacing.Y;
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() - spacing + gap);
    }

    private static void Paint(Vector2 min, Vector2 size, string game, bool selected, bool showCheckbox)
    {
        using var font = UiFonts.Push(TextSize.Small);

        var scale = ImGuiHelpers.GlobalScale;
        var drawList = ImGui.GetWindowDrawList();
        var max = min + size;
        var rounding = size.Y * 0.5f;
        var (_, accent) = EventCardRenderer.GetGameTypeColors(game);
        var outline = accent with { W = selected ? StrongOpacity : QuietOpacity };
        var isHovered = showCheckbox && ImGui.IsItemHovered();
        var fill = ImGui.GetColorU32(isHovered ? ImGuiCol.FrameBgHovered : ImGuiCol.FrameBg);
        var textColour = ImGui.GetColorU32(selected ? accent : accent with { W = StrongOpacity });
        var textLeft = min.X + (SidePadding * scale);
        var textTop = min.Y + (VerticalPadding * scale);

        drawList.AddRectFilled(min, max, fill, rounding);
        drawList.AddRect(min, max, ImGui.GetColorU32(outline), rounding, ImDrawFlags.None, OutlineSize * scale);

        if (showCheckbox)
        {
            var boxSize = ImGui.GetTextLineHeight();
            PaintCheckbox(drawList, new Vector2(textLeft, textTop), boxSize, accent, selected);
            textLeft += boxSize + (Gap * scale);
        }

        drawList.AddText(new Vector2(textLeft, textTop), textColour, game);
    }

    private static void PaintCheckbox(ImDrawListPtr drawList, Vector2 min, float size, Vector4 accent, bool selected)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var max = min + new Vector2(size);
        var rounding = 3f * scale;

        if (!selected)
        {
            var outline = ImGui.GetColorU32(accent with { W = StrongOpacity });
            drawList.AddRect(min, max, outline, rounding, ImDrawFlags.None, OutlineSize * scale);
            return;
        }

        var tick = ImGui.GetColorU32(ImGuiCol.FrameBg);
        var thickness = 2f * scale;
        var left = min + new Vector2(size * 0.22f, size * 0.52f);
        var bottom = min + new Vector2(size * 0.42f, size * 0.72f);
        var right = min + new Vector2(size * 0.78f, size * 0.26f);
        drawList.AddRectFilled(min, max, ImGui.GetColorU32(accent), rounding);
        drawList.AddLine(left, bottom, tick, thickness);
        drawList.AddLine(bottom, right, tick, thickness);
    }
}
