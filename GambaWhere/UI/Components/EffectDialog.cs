using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Services;
using GambaWhere.UI.CardEffects;
using PluginUI.Components;

namespace GambaWhere.UI.Components;

internal static class EffectDialog
{
    private const float ThemeRounding = 14f;
    private const string CloseLabel = "Close";

    private static readonly Vector2 UnclippedMin = new(-10000f);
    private static readonly Vector2 UnclippedMax = new(100000f);

    internal static void Open(string id) => UiDialog.Open(id);

    internal static UiDialog.Scope BeginWithFoil(string id, CardEffectType effect, ImageService images)
    {
        var dialog = UiDialog.Begin(id, closeLabel: CloseLabel);
        if (!dialog.Success || effect == CardEffectType.None)
            return dialog;

        var min = ImGui.GetWindowPos();
        var max = min + ImGui.GetWindowSize();
        using (ImRaii.PushClipRect(UnclippedMin, UnclippedMax, false))
        {
            EffectBackdrop.DrawFoil(effect, min, max, images);
            DrawBorder(effect, min, max);
        }

        return dialog;
    }

    internal static UiDialog.Scope BeginWithFill(string id, CardEffectType effect, string seedText, ImageService images)
    {
        var dialog = UiDialog.Begin(id, closeLabel: CloseLabel);
        if (!dialog.Success || effect == CardEffectType.None)
            return dialog;

        var min = ImGui.GetWindowPos();
        var max = min + ImGui.GetWindowSize();
        using (ImRaii.PushClipRect(UnclippedMin, UnclippedMax, false))
        {
            EffectBackdrop.DrawFill(effect, seedText, min, max, images);
            DrawBorder(effect, min, max);
        }

        return dialog;
    }

    private static void DrawBorder(CardEffectType effect, Vector2 min, Vector2 max)
    {
        var rounding = EffectBackdrop.RoundingFor(effect, ThemeRounding);
        CardEffectDrawer.DrawBorder(ImGui.GetWindowDrawList(), effect, min, max, rounding, ImGui.GetTime());
    }
}
