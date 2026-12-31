using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using GambaWhere.Services;

namespace GambaWhere.UI.CardEffects;

public static class GalaxyCardEffect
{
    private const string NebulaImage = "Profile Cards/galaxycard.png";

    public static readonly Vector4 BaseColour = new(0.04f, 0.04f, 0.09f, 1f);

    private static readonly Vector4 SpaceTop = new(0.03f, 0.03f, 0.08f, 0.85f);
    private static readonly Vector4 SpaceBottom = new(0.10f, 0.05f, 0.18f, 0.85f);
    private static readonly Vector4 StarWhite = new(0.90f, 0.93f, 1f, 1f);
    private static readonly Vector4 StarWarm = new(1f, 0.88f, 0.76f, 1f);
    private static readonly Vector4 StarCool = new(0.72f, 0.84f, 1f, 1f);

    private static readonly Vector4[] NebulaBlobs =
    [
        new(0.32f, 0.14f, 0.52f, 1f),
        new(0.13f, 0.20f, 0.55f, 1f),
        new(0.55f, 0.13f, 0.42f, 1f),
        new(0.10f, 0.35f, 0.50f, 1f),
    ];

    public static void DrawGalaxyFill(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed, ImageService images)
    {
        var rng = seed == 0 ? 1u : seed;

        dl.PushClipRect(min, max, true);
        DrawSpaceGradient(dl, min, max);
        DrawNebula(dl, min, max, time, rng, images, 0.30f);
        DrawStarLayer(dl, min, max, time, rng ^ 0x1A2Bu, 34, 0.55f, 1.0f, 0.012f, StarCool);
        DrawStarLayer(dl, min, max, time, rng ^ 0x5C3Du, 22, 0.85f, 1.5f, 0.024f, StarWhite);
        DrawStarLayer(dl, min, max, time, rng ^ 0x9E77u, 12, 1.20f, 2.1f, 0.042f, StarWarm);
        DrawTwinkles(dl, min, max, time, rng ^ 0xB17Fu, 8);
        DrawShootingStar(dl, min, max, time, rng);
        DrawVignette(dl, min, max);
        dl.PopClipRect();
    }

    public static void DrawGalaxyFoil(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, ImageService images)
    {
        const uint rng = 0x6A09u;

        dl.PushClipRect(min, max, true);
        DrawSpaceGradient(dl, min, max);
        DrawNebula(dl, min, max, time, rng, images, 0.22f);
        DrawStarLayer(dl, min, max, time, rng ^ 0x1A2Bu, 28, 0.55f, 1.0f, 0.010f, StarCool);
        DrawStarLayer(dl, min, max, time, rng ^ 0x5C3Du, 16, 0.85f, 1.5f, 0.020f, StarWhite);
        DrawTwinkles(dl, min, max, time, rng ^ 0xB17Fu, 5);
        DrawVignette(dl, min, max);
        dl.PopClipRect();
    }

    public static void DrawGalaxyBorder(ImDrawListPtr dl, Vector2 min, Vector2 max, float rounding, double time)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var thickness = 3f * scale;
        var glow = 7.5f * scale;
        var pts = CardEffectHelpers.BuildRoundedRectPerimeter(min, max, rounding, 10);
        var n = pts.Count;
        if (n < 2)
            return;

        var t = (float)time;

        for (var i = 0; i < n; i++)
            dl.AddLine(pts[i], pts[(i + 1) % n],
                ImGui.GetColorU32(RingColour(i / (float)n - t * 0.15f) with { W = 0.20f }), glow);

        for (var i = 0; i < n; i++)
            dl.AddLine(pts[i], pts[(i + 1) % n],
                ImGui.GetColorU32(RingColour(i / (float)n - t * 0.15f)), thickness);

        var tail = Math.Max(2, n / 6);
        var head = (int)(CardEffectHelpers.Frac(t * 0.12f) * n);
        for (var k = 0; k < tail; k++)
        {
            var idx = (head + k) % n;
            var fade = 1f - k / (float)tail;
            dl.AddLine(pts[idx], pts[(idx + 1) % n],
                ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.55f * fade)), thickness);
        }
    }

    private static Vector4 RingColour(float u)
    {
        var f = CardEffectHelpers.Frac(u);
        var tri = f < 0.5f ? f * 2f : (1f - f) * 2f;
        return CardEffectHelpers.Hsv(0.58f + 0.30f * tri, 0.55f, 1f, 0.95f);
    }

    private static void DrawSpaceGradient(ImDrawListPtr dl, Vector2 min, Vector2 max)
    {
        var top = ImGui.GetColorU32(SpaceTop);
        var bottom = ImGui.GetColorU32(SpaceBottom);
        dl.AddRectFilledMultiColor(min, max, top, top, bottom, bottom);
    }

    private static void DrawNebula(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed, ImageService images, float alpha)
    {
        var tex = images.GetBundled(NebulaImage);
        if (tex == null)
        {
            DrawNebulaFallback(dl, min, max, time, seed, alpha);
            return;
        }

        var size = max - min;
        if (size.X <= 0f || size.Y <= 0f)
            return;

        var (uv0, uv1) = CardEffectHelpers.DriftingUv(tex.Width, tex.Height, size.X / size.Y, (float)time);
        dl.AddImage(tex.Handle, min, max, uv0, uv1, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, alpha)));
    }

    private static void DrawNebulaFallback(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed, float alpha)
    {
        var t = (float)time;
        var w = max.X - min.X;
        var h = max.Y - min.Y;
        var span = MathF.Max(w, h);
        var rng = seed;

        for (var i = 0; i < NebulaBlobs.Length; i++)
        {
            var bx = 0.15f + CardEffectHelpers.NextFloat(ref rng) * 0.70f;
            var by = 0.15f + CardEffectHelpers.NextFloat(ref rng) * 0.70f;
            var radius = span * (0.28f + CardEffectHelpers.NextFloat(ref rng) * 0.24f);
            var drift = 0.05f + CardEffectHelpers.NextFloat(ref rng) * 0.09f;
            var phase = CardEffectHelpers.NextFloat(ref rng) * MathF.Tau;

            var c = new Vector2(
                min.X + bx * w + MathF.Sin(t * drift + phase) * w * 0.05f,
                min.Y + by * h + MathF.Cos(t * drift * 0.8f + phase) * h * 0.05f);

            var colour = NebulaBlobs[i];
            dl.AddCircleFilled(c, radius, ImGui.GetColorU32(colour with { W = alpha * 0.22f }), 32);
            dl.AddCircleFilled(c, radius * 0.66f, ImGui.GetColorU32(colour with { W = alpha * 0.26f }), 32);
            dl.AddCircleFilled(c, radius * 0.36f, ImGui.GetColorU32(colour with { W = alpha * 0.30f }), 28);
        }
    }

    private static void DrawStarLayer(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed,
        int count, float minRadius, float maxRadius, float speed, Vector4 colour)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var t = (float)time;
        var w = max.X - min.X;
        var h = max.Y - min.Y;
        var rng = seed == 0 ? 1u : seed;

        for (var i = 0; i < count; i++)
        {
            var bx = CardEffectHelpers.NextFloat(ref rng);
            var by = CardEffectHelpers.NextFloat(ref rng);
            var radius = (minRadius + CardEffectHelpers.NextFloat(ref rng) * (maxRadius - minRadius)) * scale;
            var phase = CardEffectHelpers.NextFloat(ref rng) * MathF.Tau;
            var alpha = 0.30f + CardEffectHelpers.NextFloat(ref rng) * 0.45f;

            var x = min.X + CardEffectHelpers.Frac(bx - t * speed) * w;
            var y = min.Y + by * h;
            var flicker = 0.85f + 0.15f * MathF.Sin(t * 1.1f + phase);

            dl.AddCircleFilled(new Vector2(x, y), radius, ImGui.GetColorU32(colour with { W = alpha * flicker }), 6);
        }
    }

    private static void DrawTwinkles(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed, int count)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var t = (float)time;
        var w = max.X - min.X;
        var h = max.Y - min.Y;
        var rng = seed == 0 ? 1u : seed;

        for (var i = 0; i < count; i++)
        {
            var bx = CardEffectHelpers.NextFloat(ref rng);
            var by = CardEffectHelpers.NextFloat(ref rng);
            var phase = CardEffectHelpers.NextFloat(ref rng) * MathF.Tau;
            var speed = 1.1f + CardEffectHelpers.NextFloat(ref rng) * 0.9f;

            var pulse = MathF.Max(0f, MathF.Sin(t * speed + phase));
            var alpha = pulse * pulse * 0.85f;
            if (alpha < 0.03f)
                continue;

            var c = new Vector2(min.X + bx * w, min.Y + by * h);
            var radius = (1.6f + pulse * 2.8f) * scale;
            DrawStarCross(dl, c, radius, ImGui.GetColorU32(StarWhite with { W = alpha }));
        }
    }

    private static void DrawStarCross(ImDrawListPtr dl, Vector2 c, float r, uint col)
    {
        var thickness = MathF.Max(1f, r * 0.28f);
        dl.AddLine(new Vector2(c.X - r, c.Y), new Vector2(c.X + r, c.Y), col, thickness);
        dl.AddLine(new Vector2(c.X, c.Y - r), new Vector2(c.X, c.Y + r), col, thickness);
    }

    private static void DrawShootingStar(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed)
    {
        const float period = 7f;
        const float travel = 0.85f;

        var scale = ImGuiHelpers.GlobalScale;
        var w = max.X - min.X;
        var h = max.Y - min.Y;

        var rng = seed;
        var offset = CardEffectHelpers.NextFloat(ref rng);
        var startY = 0.08f + CardEffectHelpers.NextFloat(ref rng) * 0.45f;
        var startX = -0.15f + CardEffectHelpers.NextFloat(ref rng) * 0.30f;

        var cycle = CardEffectHelpers.Frac((float)time / period + offset);
        if (cycle > travel)
            return;

        var progress = cycle / travel;
        var fade = MathF.Min(1f, progress / 0.15f) * MathF.Min(1f, (1f - progress) / 0.30f);
        if (fade <= 0f)
            return;

        var dir = Vector2.Normalize(new Vector2(1f, 0.55f));
        var distance = (w + h) * 1.10f;
        var head = new Vector2(min.X + startX * w, min.Y + startY * h) + dir * (distance * progress);
        var tailLength = MathF.Min(w, h) * 0.42f;

        const int segments = 8;
        for (var s = 0; s < segments; s++)
        {
            var f0 = s / (float)segments;
            var f1 = (s + 1) / (float)segments;
            var a = head - dir * (tailLength * f0);
            var b = head - dir * (tailLength * f1);
            var alpha = (1f - f0) * (1f - f0) * 0.75f * fade;
            var thickness = (2.2f - 1.7f * f0) * scale;
            dl.AddLine(a, b, ImGui.GetColorU32(StarWhite with { W = alpha }), thickness);
        }

        dl.AddCircleFilled(head, 2.4f * scale, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.90f * fade)), 10);
        dl.AddCircleFilled(head, 4.6f * scale, ImGui.GetColorU32(StarCool with { W = 0.28f * fade }), 12);
    }

    private static void DrawVignette(ImDrawListPtr dl, Vector2 min, Vector2 max)
    {
        var band = (max.Y - min.Y) * 0.30f;
        var edge = ImGui.GetColorU32(new Vector4(0.02f, 0.02f, 0.06f, 0.42f));
        var clear = ImGui.GetColorU32(new Vector4(0.02f, 0.02f, 0.06f, 0f));
        dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + band), edge, edge, clear, clear);
        dl.AddRectFilledMultiColor(new Vector2(min.X, max.Y - band), max, clear, clear, edge, edge);
    }
}
