using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Services;
using GambaWhere.UI.CardEffects;
using PluginUI.Components;

namespace GambaWhere.UI.Components;

internal static class EffectCard
{
    private const float ThemeRounding = 10f;

    internal static Scope Begin(
        string id,
        CardEffectType effect,
        string seedText,
        ImageService images,
        bool stretch = false,
        bool accent = false) => new(id, effect, seedText, images, stretch, accent);

    private static void DrawEffect(CardEffectType effect, string seedText, ImageService images, Vector2 visibleMin, Vector2 visibleMax)
    {
        var min = ImGui.GetWindowPos();
        var max = min + ImGui.GetWindowSize();
        var clipMin = Vector2.Max(min, visibleMin);
        var clipMax = Vector2.Min(max, visibleMax);

        using (ImRaii.PushClipRect(clipMin, clipMax, false))
            EffectBackdrop.DrawFill(effect, seedText, min, max, images);

        var rounding = EffectBackdrop.RoundingFor(effect, ThemeRounding);
        CardEffectDrawer.DrawBorderInChild(effect, min, max, rounding, ImGui.GetTime(), visibleMin, visibleMax);
    }

    internal ref struct Scope : IDisposable
    {
        private UiCard.Scope card;

        internal Scope(string id, CardEffectType effect, string seedText, ImageService images, bool stretch, bool accent)
        {
            var outerDrawList = ImGui.GetWindowDrawList();
            var visibleMin = outerDrawList.GetClipRectMin();
            var visibleMax = outerDrawList.GetClipRectMax();

            card = UiCard.Begin(id, CardStyle.Panel, stretch: stretch, accent: accent);
            if (!card.Success || effect == CardEffectType.None)
                return;

            DrawEffect(effect, seedText, images, visibleMin, visibleMax);
        }

        internal readonly bool Success => card.Success;

        internal readonly CardFooter BeginFooter() => card.BeginFooter();

        public void Dispose() => card.Dispose();
    }
}
