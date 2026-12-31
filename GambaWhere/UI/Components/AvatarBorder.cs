using System.Numerics;

namespace GambaWhere.UI.Components;

internal static class AvatarBorder
{
    internal static string? ImagePath(string? borderStyle, bool boosterFallback)
    {
        var effective = borderStyle ?? (boosterFallback ? "booster" : "none");
        return effective switch
        {
            "booster" => "Profile Borders/boosterborder.png",
            "gwbeta"  => "Profile Borders/gwbetaborder.png",
            "hearts"  => "Profile Borders/heartsborder.png",
            "highroller" => "Profile Borders/highrollerborder.png",
            "galaxy"  => "Profile Borders/galaxyborder.png",
            "halloween" => "Profile Borders/halloweenborder.png",
            "christmas" => "Profile Borders/christmasborder.png",
            _         => null,
        };
    }

    internal static AvatarGlow? Glow(string? borderStyle) => borderStyle switch
    {
        "halloween" => new AvatarGlow(new Vector4(1f, 0.55f, 0.10f, 1f), 0.50f, 0.14f, 0.06f, 0.22f, 0.45f),
        _           => null,
    };
}

internal readonly record struct AvatarGlow(Vector4 Colour, float Radius, float OuterWidth, float InnerWidth, float OuterAlpha, float InnerAlpha);
