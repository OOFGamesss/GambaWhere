using Dalamud.Bindings.ImGui;
using GambaWhere.Models;
using GambaWhere.Services;
using GambaWhere.UI.CardEffects;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class GambaEventsTab
{
    private const string InfoPopupId = "##GambaGameInfoPopup";
    private const string ProfilePopupId = "##GambaProfilePopup";

    private string? _infoPopupEventId;
    private bool _openInfoRequested;
    private string? _profilePopupEventId;
    private bool _openProfileRequested;

    private void OpenGameInfo(EventResponse ev)
    {
        _infoPopupEventId = ev.Id;
        _openInfoRequested = true;
    }

    private void OpenProfile(EventResponse ev)
    {
        _profilePopupEventId = ev.Id;
        _openProfileRequested = true;
    }

    private void DrawInfoDialog()
    {
        if (_openInfoRequested)
        {
            EffectDialog.Open(InfoPopupId);
            _openInfoRequested = false;
        }

        var ev = FindEvent(_infoPopupEventId);
        var effect = ev == null ? CardEffectType.None : GetCardEffect(ev);
        using var dialog = EffectDialog.BeginWithFoil(InfoPopupId, effect, _imageService);
        if (!dialog.Success)
            return;

        if (ev == null)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        DrawInfoHeading(ev);
        UiDivider.Draw();
        DrawInfoDescription(ev);
        DrawInfoRules(ev);
        DrawInfoLocation(ev);
        DrawInfoDiscord(ev);
        DrawInfoButtons(ev);
    }

    private void DrawInfoButtons(EventResponse ev)
    {
        using var columns = UiColumns.Begin("actions", [1f, 1f], 0f);
        DrawTeleportButton(ev, Variant.Primary);

        columns.Next();
        DrawFindInPfButton(ev, isIconOnly: false);
    }

    private void DrawProfilePopup()
    {
        var ev = FindEvent(_profilePopupEventId);
        var data = ev == null
            ? null
            : new ProfilePopup.Data
            {
                DisplayName = EventCardRenderer.FormatDisplayName(ev.CharacterName),
                ProfileImageUrl = ev.ProfileImageUrl,
                Bio = ev.Bio,
                PreferredGames = ev.PreferredGames,
                Booster = ev.Booster,
                BorderStyle = ev.BorderStyle,
                CardEffectStyle = ev.CardEffectStyle,
            };

        ProfilePopup.Draw(ProfilePopupId, ref _openProfileRequested, _imageService, data);
    }

    private static bool HasProfile(EventResponse ev) =>
        !string.IsNullOrWhiteSpace(ev.ProfileImageUrl)
        || !string.IsNullOrWhiteSpace(ev.Bio)
        || ev.PreferredGames.Count > 0
        || ev.Booster;

    private static void DrawInfoHeading(EventResponse ev)
    {
        var venueLine = VenueLine(ev.VenueName);

        using var columns = UiColumns.Begin("heading", [1f, 0f], 0f);
        using (UiList.Begin())
        {
            UiText.Draw(EventCardRenderer.FormatDisplayName(ev.CharacterName), Tone.Accent, TextSize.Heading);
            if (venueLine.Length > 0)
                UiText.Draw(venueLine, Tone.Muted);
        }

        columns.Next();
        if (!string.IsNullOrWhiteSpace(ev.Game))
            GamePill.Draw(ev.Game);
    }

    private static void DrawInfoDescription(EventResponse ev)
    {
        if (ev.Description == SessionService.BreakMessage)
        {
            EventCardRenderer.DrawBreakBadge();
            return;
        }

        if (!string.IsNullOrWhiteSpace(ev.Description))
            UiText.Draw(ev.Description);
    }

    private static void DrawInfoRules(EventResponse ev)
    {
        if (ev.Rules.Count == 0)
        {
            UiText.Draw("No rules listed.", Tone.Muted);
            return;
        }

        RuleList.Draw(ev.Rules);
    }

    private static void DrawInfoLocation(EventResponse ev)
    {
        using var list = UiList.Begin();
        UiText.Draw("Location", Tone.Muted);
        UiText.Draw(ev.Location, Tone.Primary);
    }

    private static void DrawInfoDiscord(EventResponse ev)
    {
        if (string.IsNullOrWhiteSpace(ev.DiscordUrl))
            return;

        using var list = UiList.Begin();
        UiText.Draw("Discord", Tone.Muted);
        RuleList.DrawLink("discord", ev.DiscordUrl);
    }
}
