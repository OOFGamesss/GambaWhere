using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.Models;
using GambaWhere.UI.Components;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class UpcomingGambaEventsTab
{
    private const float MinimumCardWidth = 340f;
    private const float AvatarSize = 48f;
    private const float OwnerButtonsStackWidth = 372f;
    private const int DescriptionLines = 2;

    private static readonly Vector2 PictureSize = new(AvatarSize);
    private static readonly float[] CardWeights = [1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f];

    private void DrawCardGrid(List<ScheduledEventResponse> schedules)
    {
        var ownSessions = _scheduledSessions.Snapshot();
        var columnCount = CountCardColumns();
        for (var first = 0; first < schedules.Count; first += columnCount)
            DrawCardLine(schedules, first, columnCount, ownSessions);
    }

    private void DrawCardLine(
        List<ScheduledEventResponse> schedules,
        int first,
        int columnCount,
        IReadOnlyList<ScheduledSessionSnapshot> ownSessions)
    {
        var end = Math.Min(first + columnCount, schedules.Count);

        using var lineId = ImRaii.PushId(first);
        using var columns = UiColumns.Begin("cards", CardWeights.AsSpan(0, columnCount), 0f);
        for (var i = first; i < end; i++)
        {
            if (i > first)
                columns.Next();

            var isMine = IsOwnSession(ownSessions, schedules[i].Id);
            DrawScheduleCard(schedules[i], isMine);
        }
    }

    private void DrawScheduleCard(ScheduledEventResponse schedule, bool isMine)
    {
        var effect = GetCardEffect(schedule);

        using var id = ImRaii.PushId(schedule.Id);
        using var card = EffectCard.Begin("card", effect, schedule.CharacterName, _imageService, stretch: true, accent: isMine);
        if (!card.Success)
            return;

        DrawCardHeading(schedule);
        DrawTimeRow(schedule);
        DrawCardBody(schedule);

        using var footer = card.BeginFooter();
        if (isMine)
            DrawOwnerButtons(schedule);
        else
            DrawDetailsButton(schedule, Variant.Primary);
    }

    private void DrawCardHeading(ScheduledEventResponse schedule)
    {
        var displayName = EventCardRenderer.FormatDisplayName(schedule.CharacterName);
        var tooltip = HasProfile(schedule) ? "View profile" : string.Empty;

        using var columns = UiColumns.Begin("heading", [1f, 0f], 0f);
        ProfileAvatar.DrawInCard(_imageService, schedule.ProfileImageUrl, AvatarSize, schedule.BorderStyle, schedule.Booster);
        if (CardHeading.DrawBesidePicture(displayName, VenueLine(schedule.VenueName), tooltip))
            OpenProfile(schedule);

        columns.Next();
        if (!string.IsNullOrWhiteSpace(schedule.Game))
            GamePill.Draw(schedule.Game);
    }

    private void DrawCardBody(ScheduledEventResponse schedule)
    {
        var picture = string.IsNullOrWhiteSpace(schedule.ImageUrl) ? null : _imageService.GetFromUrl(schedule.ImageUrl);
        if (picture == null)
        {
            DrawCardDescription(schedule);
            return;
        }

        using var columns = UiColumns.Begin("body", [1f, 0f], 0f);
        DrawCardDescription(schedule);

        columns.Next();
        UiImage.Draw(picture, PictureSize);
    }

    private void DrawCardDescription(ScheduledEventResponse schedule)
    {
        if (string.IsNullOrWhiteSpace(schedule.Description))
            return;

        var width = ImGui.GetContentRegionAvail().X;
        var text = TextTruncate.ToLines(schedule.Description, width, DescriptionLines);
        UiText.Draw(text, Tone.Primary);

        var min = ImGui.GetItemRectMin();
        var height = ImGui.GetItemRectSize().Y;
        ImGui.SetCursorScreenPos(min);
        if (ImGui.InvisibleButton("##description", new Vector2(width, height)))
            OpenDetails(schedule);

        if (ImGui.IsItemHovered())
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
    }

    private void DrawDetailsButton(ScheduledEventResponse schedule, Variant variant)
    {
        if (UiButton.Draw("details", FontAwesomeIcon.InfoCircle, "Details", variant, fill: true))
            OpenDetails(schedule);
    }

    private void DrawOwnerButtons(ScheduledEventResponse schedule)
    {
        using var columns = UiColumns.Begin("actions", [1f, 1f], OwnerButtonsStackWidth);
        using (var first = UiColumns.Begin("detailsAndStart", [1.2f, 1f], 0f))
        {
            DrawDetailsButton(schedule, Variant.Secondary);

            first.Next();
            if (UiButton.Draw("start", FontAwesomeIcon.Play, "Start", Variant.Success, fill: true))
                RequestStart(schedule);
        }

        columns.Next();
        using (var second = UiColumns.Begin("editAndCancel", [1f, 1.2f], 0f))
        {
            if (UiButton.Draw("edit", FontAwesomeIcon.Pen, "Edit", Variant.Secondary, fill: true))
                OpenEdit(schedule);

            second.Next();
            if (UiButton.Draw("cancel", FontAwesomeIcon.Times, "Cancel", Variant.Danger, fill: true))
                RequestCancel(schedule);
        }
    }

    private static int CountCardColumns()
    {
        var minimumWidth = MinimumCardWidth * ImGuiHelpers.GlobalScale;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var available = ImGui.GetContentRegionAvail().X;
        var fittingColumns = (int)((available + gap) / (minimumWidth + gap));
        return Math.Clamp(fittingColumns, 1, CardWeights.Length);
    }

    private static bool IsOwnSession(IReadOnlyList<ScheduledSessionSnapshot> ownSessions, string scheduleId)
    {
        for (var i = 0; i < ownSessions.Count; i++)
        {
            if (ownSessions[i].Id == scheduleId)
                return true;
        }

        return false;
    }

    private static void DrawTimeRow(ScheduledEventResponse schedule)
    {
        var tone = ServerTime.IsWithinHour(schedule.ScheduledFor) ? Tone.Highlight : Tone.Primary;

        using var row = UiRow.Begin("time");
        row.Icon(FontAwesomeIcon.CalendarAlt, tone, string.Empty);
        row.Value(ServerTime.FormatCountdown(schedule.ScheduledFor), tone);
        row.FittedText(ServerTime.FormatServerTime(schedule.ScheduledFor), tone);
    }
}
