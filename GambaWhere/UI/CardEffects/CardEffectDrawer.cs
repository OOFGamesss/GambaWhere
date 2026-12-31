using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using GambaWhere.Services;

namespace GambaWhere.UI.CardEffects;

public static class CardEffectDrawer
{
    public static void DrawFill(ImDrawListPtr dl, CardEffectType effect, Vector2 min, Vector2 max, double time, uint seed, ImageService images)
    {
        switch (effect)
        {
            case CardEffectType.Booster:
                BoosterCardEffect.DrawHolographicFill(dl, min, max, time, seed);
                break;
            case CardEffectType.Beta:
                BetaCardEffect.DrawLightningFill(dl, min, max, time, seed);
                break;
            case CardEffectType.Hearts:
                HeartsCardEffect.DrawHeartsFill(dl, min, max, time, seed);
                break;
            case CardEffectType.HighRoller:
                HighRollerCardEffect.DrawHighRollerFill(dl, min, max, time, seed);
                break;
            case CardEffectType.Galaxy:
                GalaxyCardEffect.DrawGalaxyFill(dl, min, max, time, seed, images);
                break;
            case CardEffectType.Halloween:
                HalloweenCardEffect.DrawHalloweenFill(dl, min, max, time, seed, images);
                break;
            case CardEffectType.Christmas:
                ChristmasCardEffect.DrawChristmasFill(dl, min, max, time, seed, images);
                break;
        }
    }

    public static void DrawFoil(ImDrawListPtr dl, CardEffectType effect, Vector2 min, Vector2 max, double time, ImageService images)
    {
        switch (effect)
        {
            case CardEffectType.Booster:
                BoosterCardEffect.DrawHolographicFoil(dl, min, max, time);
                break;
            case CardEffectType.Beta:
                BetaCardEffect.DrawLightningFoil(dl, min, max, time);
                break;
            case CardEffectType.Hearts:
                HeartsCardEffect.DrawHeartsFoil(dl, min, max, time);
                break;
            case CardEffectType.HighRoller:
                HighRollerCardEffect.DrawHighRollerFoil(dl, min, max, time);
                break;
            case CardEffectType.Galaxy:
                GalaxyCardEffect.DrawGalaxyFoil(dl, min, max, time, images);
                break;
            case CardEffectType.Halloween:
                HalloweenCardEffect.DrawHalloweenFoil(dl, min, max, time, images);
                break;
            case CardEffectType.Christmas:
                ChristmasCardEffect.DrawChristmasFoil(dl, min, max, time, images);
                break;
        }
    }

    public static void DrawBorder(ImDrawListPtr dl, CardEffectType effect, Vector2 min, Vector2 max, float rounding, double time)
    {
        switch (effect)
        {
            case CardEffectType.Booster:
                BoosterCardEffect.DrawHolographicBorder(dl, min, max, rounding, time);
                break;
            case CardEffectType.Beta:
                BetaCardEffect.DrawLightningBorder(dl, min, max, rounding, time);
                break;
            case CardEffectType.Hearts:
                HeartsCardEffect.DrawHeartsBorder(dl, min, max, rounding, time);
                break;
            case CardEffectType.Galaxy:
                GalaxyCardEffect.DrawGalaxyBorder(dl, min, max, rounding, time);
                break;
            case CardEffectType.Halloween:
                HalloweenCardEffect.DrawHalloweenBorder(dl, min, max, rounding, time);
                break;
            case CardEffectType.Christmas:
                ChristmasCardEffect.DrawChristmasBorder(dl, min, max, rounding, time);
                break;
        }
    }

    public static bool HasCustomBorder(CardEffectType effect) => effect switch
    {
        CardEffectType.Booster or CardEffectType.Beta or CardEffectType.Hearts or CardEffectType.Galaxy or CardEffectType.Halloween or CardEffectType.Christmas => true,
        _ => false,
    };

    public static void DrawBorderInChild(CardEffectType effect, Vector2 min, Vector2 max, float rounding, double time,
        Vector2 clipMin, Vector2 clipMax)
    {
        if (!HasCustomBorder(effect)) return;
        var dl = ImGui.GetWindowDrawList();
        var bleed = 10f * ImGuiHelpers.GlobalScale;
        dl.PushClipRect(
            new Vector2(min.X - bleed, Math.Max(min.Y - bleed, clipMin.Y)),
            new Vector2(max.X + bleed, Math.Min(max.Y + bleed, clipMax.Y)),
            false);
        DrawBorder(dl, effect, min, max, rounding, time);
        dl.PopClipRect();
    }
}
