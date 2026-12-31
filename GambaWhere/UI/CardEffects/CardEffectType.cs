using System.Numerics;

namespace GambaWhere.UI.CardEffects;

public enum CardEffectType { None, Booster, Beta, Hearts, HighRoller, Galaxy, Halloween, Christmas }

public static class CardEffectResolver
{
    public static CardEffectType Resolve(string? style, bool booster) => style switch
    {
        "booster" => CardEffectType.Booster,
        "gwbeta" => CardEffectType.Beta,
        "hearts" => CardEffectType.Hearts,
        "highroller" => CardEffectType.HighRoller,
        "galaxy" => CardEffectType.Galaxy,
        "halloween" => CardEffectType.Halloween,
        "christmas" => CardEffectType.Christmas,
        null when booster => CardEffectType.Booster,
        _ => CardEffectType.None
    };

    public static Vector4? BaseColour(CardEffectType effect) => effect switch
    {
        CardEffectType.Booster => BoosterCardEffect.BaseColour,
        CardEffectType.Beta => null,
        CardEffectType.Hearts => null,
        CardEffectType.HighRoller => null,
        CardEffectType.Galaxy => GalaxyCardEffect.BaseColour,
        CardEffectType.Halloween => HalloweenCardEffect.BaseColour,
        CardEffectType.Christmas => ChristmasCardEffect.BaseColour,
        _ => null
    };
}
