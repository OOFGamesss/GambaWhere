using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using GambaWhere.Services;

namespace GambaWhere.UI.CardEffects;

public static class HalloweenCardEffect
{
    private const string SceneImage = "Profile Cards/halloweencard.png";

    public static readonly Vector4 BaseColour = new(0.07f, 0.04f, 0.10f, 1f);

    private static readonly Vector4 DuskTop = new(0.09f, 0.04f, 0.14f, 0.85f);
    private static readonly Vector4 DuskBottom = new(0.18f, 0.06f, 0.16f, 0.85f);
    private static readonly Vector4 Pumpkin = new(1f, 0.55f, 0.10f, 1f);
    private static readonly Vector4 Haunt = new(0.62f, 0.30f, 0.95f, 1f);
    private static readonly Vector4 Moonlight = new(1f, 0.93f, 0.70f, 1f);
    private static readonly Vector4 BatBody = new(0.05f, 0.02f, 0.08f, 1f);
    private static readonly Vector4 BatRim = new(1f, 0.62f, 0.28f, 1f);

    public static void DrawHalloweenFill(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed, ImageService images)
    {
        var rng = seed == 0 ? 1u : seed;

        dl.PushClipRect(min, max, true);
        DrawDuskGradient(dl, min, max);
        DrawScene(dl, min, max, time, images, 0.26f);
        DrawBats(dl, min, max, time, rng ^ 0xBA75u, 7);
        DrawVignette(dl, min, max);
        dl.PopClipRect();
    }

    public static void DrawHalloweenFoil(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, ImageService images)
    {
        const uint rng = 0x0C71u;

        dl.PushClipRect(min, max, true);
        DrawDuskGradient(dl, min, max);
        DrawScene(dl, min, max, time, images, 0.20f);
        DrawBats(dl, min, max, time, rng ^ 0xBA75u, 4);
        DrawVignette(dl, min, max);
        dl.PopClipRect();
    }

    public static void DrawHalloweenBorder(ImDrawListPtr dl, Vector2 min, Vector2 max, float rounding, double time)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var thickness = 3f * scale;
        var glow = 7.5f * scale;
        var pts = CardEffectHelpers.BuildRoundedRectPerimeter(min, max, rounding, 10);
        var n = pts.Count;
        if (n < 2)
            return;

        var t = (float)time;
        var flicker = Flicker(t);

        for (var i = 0; i < n; i++)
            dl.AddLine(pts[i], pts[(i + 1) % n],
                ImGui.GetColorU32(RingColour(i / (float)n - t * 0.08f) with { W = 0.24f * flicker }), glow);

        for (var i = 0; i < n; i++)
            dl.AddLine(pts[i], pts[(i + 1) % n],
                ImGui.GetColorU32(RingColour(i / (float)n - t * 0.08f) with { W = 0.95f * (0.75f + 0.25f * flicker) }), thickness);
    }

    private static Vector4 RingColour(float u)
    {
        var f = CardEffectHelpers.Frac(u);
        var tri = f < 0.5f ? f * 2f : (1f - f) * 2f;
        return Vector4.Lerp(Haunt, Pumpkin, tri * tri * (3f - 2f * tri));
    }

    private static float Flicker(float t) =>
        Math.Clamp(0.78f + 0.12f * MathF.Sin(t * 7.3f) + 0.10f * MathF.Sin(t * 12.7f + 1.3f) + 0.06f * MathF.Sin(t * 23.1f + 0.4f), 0f, 1f);

    private static void DrawDuskGradient(ImDrawListPtr dl, Vector2 min, Vector2 max)
    {
        var top = ImGui.GetColorU32(DuskTop);
        var bottom = ImGui.GetColorU32(DuskBottom);
        dl.AddRectFilledMultiColor(min, max, top, top, bottom, bottom);
    }

    private static void DrawScene(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, ImageService images, float alpha)
    {
        var tex = images.GetBundled(SceneImage);
        if (tex == null)
        {
            DrawSceneFallback(dl, min, max, alpha);
            return;
        }

        var size = max - min;
        if (size.X <= 0f || size.Y <= 0f)
            return;

        var (uv0, uv1) = CardEffectHelpers.DriftingUv(tex.Width, tex.Height, size.X / size.Y, (float)time);
        dl.AddImage(tex.Handle, min, max, uv0, uv1, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, alpha)));
    }

    private static void DrawSceneFallback(ImDrawListPtr dl, Vector2 min, Vector2 max, float alpha)
    {
        var w = max.X - min.X;
        var h = max.Y - min.Y;
        var c = new Vector2(min.X + w * 0.72f, min.Y + h * 0.26f);
        var radius = MathF.Min(w, h) * 0.16f;

        dl.AddCircleFilled(c, radius * 2.2f, ImGui.GetColorU32(Moonlight with { W = alpha * 0.18f }), 40);
        dl.AddCircleFilled(c, radius * 1.5f, ImGui.GetColorU32(Moonlight with { W = alpha * 0.30f }), 36);
        dl.AddCircleFilled(c, radius, ImGui.GetColorU32(Moonlight with { W = alpha * 0.85f }), 32);
    }

    private static void DrawBats(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed, int count)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var t = (float)time;
        var w = max.X - min.X;
        var h = max.Y - min.Y;
        var rng = seed == 0 ? 1u : seed;

        for (var i = 0; i < count; i++)
        {
            var bx = CardEffectHelpers.NextFloat(ref rng);
            var by = 0.08f + CardEffectHelpers.NextFloat(ref rng) * 0.50f;
            var speed = 0.035f + CardEffectHelpers.NextFloat(ref rng) * 0.045f;
            var dir = CardEffectHelpers.NextFloat(ref rng) < 0.5f ? -1f : 1f;
            var size = (6f + CardEffectHelpers.NextFloat(ref rng) * 6f) * scale;
            var flapRate = 9f + CardEffectHelpers.NextFloat(ref rng) * 5f;
            var bobFreq = 0.9f + CardEffectHelpers.NextFloat(ref rng) * 0.9f;
            var phase = CardEffectHelpers.NextFloat(ref rng) * MathF.Tau;

            var u = CardEffectHelpers.Frac(bx + dir * t * speed);
            var env = MathF.Min(1f, u / 0.12f) * MathF.Min(1f, (1f - u) / 0.12f);
            if (env <= 0f)
                continue;

            var flap = MathF.Sin(t * flapRate + phase);
            var x = min.X + (u * 1.2f - 0.1f) * w;
            var y = min.Y + by * h + MathF.Sin(t * bobFreq + phase) * h * 0.04f + flap * size * 0.12f;
            DrawGlowingBat(dl, new Vector2(x, y), size, flap, env);
        }
    }

    private static void DrawGlowingBat(ImDrawListPtr dl, Vector2 c, float size, float flap, float alpha)
    {
        DrawBat(dl, c, size * 1.25f, flap, BatRim with { W = 0.16f * alpha });
        DrawBat(dl, c, size, flap, BatBody with { W = 0.88f * alpha });
    }

    private static void DrawBat(ImDrawListPtr dl, Vector2 c, float size, float flap, Vector4 colour)
    {
        var col = ImGui.GetColorU32(colour);
        Vector2 P(float x, float y) => c + new Vector2(x * size, y * size);

        dl.AddCircleFilled(P(0f, 0.05f), size * 0.20f, col, 12);
        dl.AddCircleFilled(P(0f, -0.20f), size * 0.14f, col, 10);
        FillTriangle(dl, P(-0.13f, -0.26f), P(-0.10f, -0.44f), P(-0.02f, -0.30f), col);
        FillTriangle(dl, P(0.13f, -0.26f), P(0.10f, -0.44f), P(0.02f, -0.30f), col);

        for (var side = -1f; side <= 1f; side += 2f)
        {
            var shoulder = P(side * 0.12f, -0.08f);
            var wrist = P(side * 0.55f, -0.25f - 0.35f * flap);
            var tip = P(side * 1.05f, -0.05f - 0.60f * flap);
            var outerScallop = P(side * 0.78f, 0.18f - 0.30f * flap);
            var innerScallop = P(side * 0.42f, 0.22f - 0.15f * flap);
            var hip = P(side * 0.10f, 0.22f);

            FillTriangle(dl, shoulder, wrist, innerScallop, col);
            FillTriangle(dl, wrist, tip, outerScallop, col);
            FillTriangle(dl, wrist, outerScallop, innerScallop, col);
            FillTriangle(dl, shoulder, innerScallop, hip, col);
        }
    }

    private static void FillTriangle(ImDrawListPtr dl, Vector2 a, Vector2 b, Vector2 c, uint col)
    {
        var cross = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (cross < 0f)
            dl.AddTriangleFilled(a, c, b, col);
        else
            dl.AddTriangleFilled(a, b, c, col);
    }

    private static void DrawVignette(ImDrawListPtr dl, Vector2 min, Vector2 max)
    {
        var band = (max.Y - min.Y) * 0.30f;
        var edge = ImGui.GetColorU32(new Vector4(0.04f, 0.02f, 0.06f, 0.45f));
        var clear = ImGui.GetColorU32(new Vector4(0.04f, 0.02f, 0.06f, 0f));
        dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + band), edge, edge, clear, clear);
        dl.AddRectFilledMultiColor(new Vector2(min.X, max.Y - band), max, clear, clear, edge, edge);
    }
}
