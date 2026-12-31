using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using GambaWhere.Services;
using GambaWhere.UI.CardEffects;

namespace GambaWhere.UI.Components;

internal static class EffectBackdrop
{
    private const float EffectRounding = 6f;

    internal static void DrawFill(CardEffectType effect, string seedText, Vector2 min, Vector2 max, ImageService images)
    {
        var drawList = ImGui.GetWindowDrawList();
        var seed = CardEffectHelpers.Seed(seedText);
        DrawBase(drawList, effect, min, max);
        CardEffectDrawer.DrawFill(drawList, effect, min, max, ImGui.GetTime(), seed, images);
    }

    internal static void DrawFoil(CardEffectType effect, Vector2 min, Vector2 max, ImageService images)
    {
        var drawList = ImGui.GetWindowDrawList();
        DrawBase(drawList, effect, min, max);
        CardEffectDrawer.DrawFoil(drawList, effect, min, max, ImGui.GetTime(), images);
    }

    internal static float RoundingFor(CardEffectType effect, float themeRounding)
    {
        var hasOwnBase = CardEffectResolver.BaseColour(effect).HasValue;
        var rounding = hasOwnBase ? EffectRounding : themeRounding;
        return rounding * ImGuiHelpers.GlobalScale;
    }

    private static void DrawBase(ImDrawListPtr drawList, CardEffectType effect, Vector2 min, Vector2 max)
    {
        var baseColour = CardEffectResolver.BaseColour(effect);
        if (baseColour is null)
            return;

        var rounding = EffectRounding * ImGuiHelpers.GlobalScale;
        drawList.AddRectFilled(min, max, ImGui.GetColorU32(baseColour.Value), rounding);
    }
}
