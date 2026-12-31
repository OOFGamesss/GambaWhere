using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using GambaWhere.Models;
using GambaWhere.UI.CardEffects;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class UpcomingGambaEventsTab
{
    private const string InfoPopupId = "##GambaUpcomingInfoPopup";
    private const string ProfilePopupId = "##GambaUpcomingProfilePopup";

    private string? _infoPopupId;
    private bool _openInfoRequested;
    private string? _profilePopupId;
    private bool _openProfileRequested;

    private void OpenDetails(ScheduledEventResponse schedule)
    {
        _infoPopupId = schedule.Id;
        _openInfoRequested = true;
    }

    private void OpenProfile(ScheduledEventResponse schedule)
    {
        _profilePopupId = schedule.Id;
        _openProfileRequested = true;
    }

    private void DrawInfoDialog()
    {
        if (_openInfoRequested)
        {
            EffectDialog.Open(InfoPopupId);
            _openInfoRequested = false;
        }

        var schedule = FindSchedule(_infoPopupId);
        var effect = schedule == null ? CardEffectType.None : GetCardEffect(schedule);
        using var dialog = EffectDialog.BeginWithFoil(InfoPopupId, effect, _imageService);
        if (!dialog.Success)
            return;

        if (schedule == null)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        DrawInfoHeading(schedule);
        UiDivider.Draw();
        DrawInfoTiming(schedule);
        if (!string.IsNullOrWhiteSpace(schedule.Description))
            UiText.Draw(schedule.Description);

        DrawInfoRules(schedule);
        DrawInfoLocation(schedule);
        DrawInfoDiscord(schedule);
    }

    private void DrawProfilePopup()
    {
        var schedule = FindSchedule(_profilePopupId);
        var data = schedule == null
            ? null
            : new ProfilePopup.Data
            {
                DisplayName = EventCardRenderer.FormatDisplayName(schedule.CharacterName),
                ProfileImageUrl = schedule.ProfileImageUrl,
                Bio = schedule.Bio,
                PreferredGames = schedule.PreferredGames,
                Booster = schedule.Booster,
                BorderStyle = schedule.BorderStyle,
                CardEffectStyle = schedule.CardEffectStyle,
            };

        ProfilePopup.Draw(ProfilePopupId, ref _openProfileRequested, _imageService, data);
    }

    private static bool HasProfile(ScheduledEventResponse schedule) =>
        !string.IsNullOrWhiteSpace(schedule.ProfileImageUrl)
        || !string.IsNullOrWhiteSpace(schedule.Bio)
        || schedule.PreferredGames.Count > 0
        || schedule.Booster;

    private static void DrawInfoHeading(ScheduledEventResponse schedule)
    {
        var venueLine = VenueLine(schedule.VenueName);

        using var columns = UiColumns.Begin("heading", [1f, 0f], 0f);
        using (UiList.Begin())
        {
            UiText.Draw(EventCardRenderer.FormatDisplayName(schedule.CharacterName), Tone.Accent, TextSize.Heading);
            if (venueLine.Length > 0)
                UiText.Draw(venueLine, Tone.Muted);
        }

        columns.Next();
        if (!string.IsNullOrWhiteSpace(schedule.Game))
            GamePill.Draw(schedule.Game);
    }

    private static void DrawInfoTiming(ScheduledEventResponse schedule)
    {
        using var list = UiList.Begin();
        DrawTimeRow(schedule);
        DrawRecurrenceRow(schedule);
    }

    private static void DrawRecurrenceRow(ScheduledEventResponse schedule)
    {
        var icon = schedule.Recurrence != ScheduleRecurrence.Once
            ? FontAwesomeIcon.Sync
            : FontAwesomeIcon.CalendarAlt;
        var text = ScheduleRecurrence.Describe(
            schedule.Recurrence, schedule.ScheduledFor, schedule.RecurrenceDay, schedule.RecurrenceWeek);

        using var row = UiRow.Begin("recurrence");
        row.Icon(icon, Tone.Muted, string.Empty);
        row.FittedText(text, Tone.Muted);
    }

    private static void DrawInfoRules(ScheduledEventResponse schedule)
    {
        if (schedule.Rules.Count == 0)
        {
            UiText.Draw("Rules are announced when the session goes live.", Tone.Muted);
            return;
        }

        RuleList.Draw(schedule.Rules);
    }

    private static void DrawInfoLocation(ScheduledEventResponse schedule)
    {
        var location = string.IsNullOrWhiteSpace(schedule.Location) ? "To be confirmed" : schedule.Location;

        using var list = UiList.Begin();
        UiText.Draw("Location", Tone.Muted);
        UiText.Draw(location, Tone.Primary);
    }

    private static void DrawInfoDiscord(ScheduledEventResponse schedule)
    {
        if (string.IsNullOrWhiteSpace(schedule.DiscordUrl))
            return;

        using var list = UiList.Begin();
        UiText.Draw("Discord", Tone.Muted);
        RuleList.DrawLink("discord", schedule.DiscordUrl);
    }
}
