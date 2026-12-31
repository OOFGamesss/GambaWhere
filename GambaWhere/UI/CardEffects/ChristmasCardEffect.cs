using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using GambaWhere.Services;

namespace GambaWhere.UI.CardEffects;

public static class ChristmasCardEffect
{
    private const string SceneImage = "Profile Cards/christmascard.png";
    private const float SceneZoom = 0.96f;
    private const float LightSpacing = 9f;

    public static readonly Vector4 BaseColour = new(0.04f, 0.08f, 0.13f, 1f);

    private static readonly Vector4 NightTop = new(0.04f, 0.09f, 0.16f, 0.85f);
    private static readonly Vector4 NightBottom = new(0.06f, 0.16f, 0.22f, 0.85f);
    private static readonly Vector4 BerryRed = new(1f, 0.22f, 0.22f, 1f);
    private static readonly Vector4 HollyGreen = new(0.25f, 0.92f, 0.40f, 1f);
    private static readonly Vector4 FairyBlue = new(0.30f, 0.60f, 1f, 1f);
    private static readonly Vector4 LightWire = new(0.08f, 0.20f, 0.12f, 0.90f);
    private static readonly Vector4 Snowflake = new(0.95f, 0.98f, 1f, 1f);
    private static readonly Vector4[] LightColours = [BerryRed, HollyGreen, FairyBlue];

    public static void DrawChristmasFill(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed, ImageService images)
    {
        var rng = seed == 0 ? 1u : seed;

        dl.PushClipRect(min, max, true);
        DrawNightGradient(dl, min, max);
        DrawScene(dl, min, max, time, images, 0.26f);
        DrawSnow(dl, min, max, time, rng ^ 0x5A0F7C31u, 35);
        DrawVignette(dl, min, max);
        dl.PopClipRect();
    }

    public static void DrawChristmasFoil(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, ImageService images)
    {
        const uint rng = 0x5B7E1C93u;

        dl.PushClipRect(min, max, true);
        DrawNightGradient(dl, min, max);
        DrawScene(dl, min, max, time, images, 0.20f);
        DrawSnow(dl, min, max, time, rng, 20);
        DrawVignette(dl, min, max);
        dl.PopClipRect();
    }

    public static void DrawChristmasBorder(ImDrawListPtr dl, Vector2 min, Vector2 max, float rounding, double time)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var pts = CardEffectHelpers.BuildRoundedRectPerimeter(min, max, rounding, 10);
        var n = pts.Count;
        if (n < 2)
            return;

        var length = 0f;
        var wire = ImGui.GetColorU32(LightWire);
        for (var i = 0; i < n; i++)
        {
            var next = pts[(i + 1) % n];
            length += Vector2.Distance(pts[i], next);
            dl.AddLine(pts[i], next, wire, scale);
        }

        var groups = Math.Max(1, (int)MathF.Round(length / (LightSpacing * scale * LightColours.Length)));
        var count = groups * LightColours.Length;
        var step = length / count;
        var t = (float)time;
        var segment = 0;
        var segmentStart = 0f;

        for (var i = 0; i < count; i++)
        {
            var target = i * step;
            var from = pts[segment];
            var to = pts[(segment + 1) % n];
            var segmentLength = Vector2.Distance(from, to);

            while (target > segmentStart + segmentLength && segment < n - 1)
            {
                segmentStart += segmentLength;
                segment++;
                from = pts[segment];
                to = pts[(segment + 1) % n];
                segmentLength = Vector2.Distance(from, to);
            }

            var along = segmentLength > 0f ? (target - segmentStart) / segmentLength : 0f;
            DrawLight(dl, Vector2.Lerp(from, to, along), i, t, scale);
        }
    }

    private static void DrawLight(ImDrawListPtr dl, Vector2 centre, int index, float t, float scale)
    {
        var colour = LightColours[index % LightColours.Length];
        var pulse = 0.55f + 0.45f * MathF.Sin(t * (1.4f + (index % 5) * 0.3f) + index * 2.399f);

        dl.AddCircleFilled(centre, 3.4f * scale, ImGui.GetColorU32(colour with { W = 0.30f * pulse }), 8);
        dl.AddCircleFilled(centre, 1.5f * scale, ImGui.GetColorU32(Vector4.Lerp(colour, Vector4.One, 0.25f) with { W = 0.55f + 0.45f * pulse }), 6);
    }

    private static void DrawNightGradient(ImDrawListPtr dl, Vector2 min, Vector2 max)
    {
        var top = ImGui.GetColorU32(NightTop);
        var bottom = ImGui.GetColorU32(NightBottom);
        dl.AddRectFilledMultiColor(min, max, top, top, bottom, bottom);
    }

    private static void DrawScene(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, ImageService images, float alpha)
    {
        var tex = images.GetBundled(SceneImage);
        if (tex == null)
            return;

        var size = max - min;
        if (size.X <= 0f || size.Y <= 0f)
            return;

        var (uv0, uv1) = CardEffectHelpers.DriftingUv(tex.Width, tex.Height, size.X / size.Y, (float)time, SceneZoom);
        dl.AddImage(tex.Handle, min, max, uv0, uv1, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, alpha)));
    }

    private static void DrawSnow(ImDrawListPtr dl, Vector2 min, Vector2 max, double time, uint seed, int count)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var t = (float)time;
        var w = max.X - min.X;
        var h = max.Y - min.Y;
        var rng = seed == 0 ? 1u : seed;

        for (var i = 0; i < count; i++)
        {
            var bx = CardEffectHelpers.NextFloat(ref rng);
            var start = CardEffectHelpers.NextFloat(ref rng);
            var speed = 0.05f + CardEffectHelpers.NextFloat(ref rng) * 0.07f;
            var radius = (0.8f + CardEffectHelpers.NextFloat(ref rng) * 1.4f) * scale;
            var swayFreq = 0.5f + CardEffectHelpers.NextFloat(ref rng) * 0.8f;
            var swayAmount = 0.008f + CardEffectHelpers.NextFloat(ref rng) * 0.020f;
            var phase = CardEffectHelpers.NextFloat(ref rng) * MathF.Tau;
            var opacity = 0.55f + CardEffectHelpers.NextFloat(ref rng) * 0.40f;

            var v = CardEffectHelpers.Frac(start + t * speed);
            var env = MathF.Min(1f, v / 0.10f) * MathF.Min(1f, (1f - v) / 0.10f);
            if (env <= 0f)
                continue;

            var x = min.X + (bx * 1.1f - 0.05f) * w + MathF.Sin(t * swayFreq + phase) * w * swayAmount;
            var y = min.Y + v * h;
            var centre = new Vector2(x, y);

            dl.AddCircleFilled(centre, radius * 2f, ImGui.GetColorU32(Snowflake with { W = 0.16f * opacity * env }), 8);
            dl.AddCircleFilled(centre, radius, ImGui.GetColorU32(Snowflake with { W = opacity * env }), 8);
        }
    }

    private static void DrawVignette(ImDrawListPtr dl, Vector2 min, Vector2 max)
    {
        var band = (max.Y - min.Y) * 0.30f;
        var edge = ImGui.GetColorU32(new Vector4(0.03f, 0.06f, 0.10f, 0.45f));
        var clear = ImGui.GetColorU32(new Vector4(0.03f, 0.06f, 0.10f, 0f));
        dl.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + band), edge, edge, clear, clear);
        dl.AddRectFilledMultiColor(new Vector2(min.X, max.Y - band), max, clear, clear, edge, edge);
    }
}
