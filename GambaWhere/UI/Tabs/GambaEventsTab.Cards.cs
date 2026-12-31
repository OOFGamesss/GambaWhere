using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Models;
using GambaWhere.Services;
using GambaWhere.UI.Components;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class GambaEventsTab
{
    private const float MinimumCardWidth = 340f;
    private const float AvatarSize = 48f;
    private const int DescriptionLines = 2;
    private const int ScrollSettleFrames = 6;
    private const float ScrollPosition = 0.2f;

    private const string TeleportTooltip =
        "Travel through Lifestream using world, housing district, ward, and plot when this listing includes them.";

    private const string LifestreamMissingTooltip =
        "Install NightmareXIV Lifestream from the plugin installer, enable it on this character, then reload plugins.";

    private static readonly Vector2 PictureSize = new(AvatarSize);
    private static readonly float[] CardWeights = [1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f];

    private string? _pendingScrollEventId;
    private string? _pendingScrollCharacter;
    private int _scrollFramesLeft;

    private void DrawCardGrid(List<EventResponse> events)
    {
        var columnCount = CountCardColumns();
        for (var first = 0; first < events.Count; first += columnCount)
            DrawCardLine(events, first, columnCount);
    }

    private void DrawCardLine(List<EventResponse> events, int first, int columnCount)
    {
        var end = Math.Min(first + columnCount, events.Count);

        using var lineId = ImRaii.PushId(first);
        using var columns = UiColumns.Begin("cards", CardWeights.AsSpan(0, columnCount), 0f);
        for (var i = first; i < end; i++)
        {
            if (i > first)
                columns.Next();

            DrawEventCard(events[i]);
            ScrollToPendingEvent(events[i]);
        }
    }

    private void DrawEventCard(EventResponse ev)
    {
        using var id = ImRaii.PushId(ev.Id);
        using var card = EffectCard.Begin("card", GetCardEffect(ev), ev.CharacterName, _imageService, stretch: true);
        if (!card.Success)
            return;

        DrawCardHeading(ev);
        DrawCardBody(ev);

        using var footer = card.BeginFooter();
        DrawCardButtons(ev);
    }

    private void ScrollToPendingEvent(EventResponse ev)
    {
        var isPendingEvent = _pendingScrollEventId == ev.Id;
        var isPendingCharacter = _pendingScrollEventId == null && _pendingScrollCharacter == ev.CharacterName;
        if (!isPendingEvent && !isPendingCharacter)
            return;

        ImGui.SetScrollHereY(ScrollPosition);
        _scrollFramesLeft--;
        if (_scrollFramesLeft > 0)
            return;

        _pendingScrollEventId = null;
        _pendingScrollCharacter = null;
    }

    private void DrawCardHeading(EventResponse ev)
    {
        var displayName = EventCardRenderer.FormatDisplayName(ev.CharacterName);
        var tooltip = HasProfile(ev) ? "View profile" : string.Empty;

        using var columns = UiColumns.Begin("heading", [1f, 0f], 0f);
        ProfileAvatar.DrawInCard(_imageService, ev.ProfileImageUrl, AvatarSize, ev.BorderStyle, ev.Booster);
        if (CardHeading.DrawBesidePicture(displayName, VenueLine(ev.VenueName), tooltip))
            OpenProfile(ev);

        columns.Next();
        if (!string.IsNullOrWhiteSpace(ev.Game))
            GamePill.Draw(ev.Game);
    }

    private void DrawCardBody(EventResponse ev)
    {
        var picture = string.IsNullOrWhiteSpace(ev.ImageUrl) ? null : _imageService.GetFromUrl(ev.ImageUrl);
        if (picture == null)
        {
            DrawCardDescription(ev);
            return;
        }

        using var columns = UiColumns.Begin("body", [1f, 0f], 0f);
        DrawCardDescription(ev);

        columns.Next();
        UiImage.Draw(picture, PictureSize);
    }

    private void DrawCardDescription(EventResponse ev)
    {
        if (ev.Description == SessionService.BreakMessage)
        {
            EventCardRenderer.DrawBreakBadge();
            return;
        }

        if (string.IsNullOrWhiteSpace(ev.Description))
            return;

        var width = ImGui.GetContentRegionAvail().X;
        var text = TextTruncate.ToLines(ev.Description, width, DescriptionLines);
        UiText.Draw(text, Tone.Primary);

        var min = ImGui.GetItemRectMin();
        var height = ImGui.GetItemRectSize().Y;
        ImGui.SetCursorScreenPos(min);
        if (ImGui.InvisibleButton("##description", new Vector2(width, height)))
            OpenGameInfo(ev);

        if (ImGui.IsItemHovered())
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
    }

    private void DrawCardButtons(EventResponse ev)
    {
        using var columns = UiColumns.Begin("actions", [1f, 1f, 0f], 0f);
        if (UiButton.Draw("gameInfo", FontAwesomeIcon.InfoCircle, "Game Info", Variant.Primary, fill: true))
            OpenGameInfo(ev);

        columns.Next();
        DrawTeleportButton(ev, Variant.Secondary);

        columns.Next();
        DrawFindInPfButton(ev, isIconOnly: true);
    }

    private void DrawTeleportButton(EventResponse ev, Variant variant)
    {
        var isAvailable = _teleport.IsLifestreamAvailable;
        var tooltip = isAvailable ? TeleportTooltip : LifestreamMissingTooltip;

        using var disabled = ImRaii.Disabled(!isAvailable);
        if (UiButton.Draw("teleport", FontAwesomeIcon.MapMarkerAlt, "Teleport", variant, fill: true, tooltip: tooltip))
            _teleport.RequestTravel(ev);
    }

    private void DrawFindInPfButton(EventResponse ev, bool isIconOnly)
    {
        var onDataCentre = IsOnCurrentDataCentre(ev);
        var searching = _pfLocator.IsRunning;
        var eligible = _pfLocator.CanFind(out var ineligibleReason);
        var tooltip = FindInPfTooltip(onDataCentre, searching, eligible, ineligibleReason);

        using var disabled = ImRaii.Disabled(!onDataCentre || searching || !eligible);
        var isClicked = isIconOnly
            ? UiIconButton.Draw("findInPf", FontAwesomeIcon.Search, tooltip)
            : UiButton.Draw("findInPf", FontAwesomeIcon.Search, "Find in PF", Variant.Secondary, fill: true, tooltip: tooltip);

        if (isClicked)
            _pfLocator.Find(ev.CharacterName);
    }

    private bool IsOnCurrentDataCentre(EventResponse ev)
    {
        var current = _playerInfo.GetCurrentDataCentre();
        if (string.IsNullOrWhiteSpace(current))
            return false;

        var eventDc = !string.IsNullOrWhiteSpace(ev.DataCentre)
            ? ev.DataCentre!
            : InferDataCentre(ev.Location);

        return string.Equals(eventDc, current, StringComparison.OrdinalIgnoreCase);
    }

    private static int CountCardColumns()
    {
        var minimumWidth = MinimumCardWidth * ImGuiHelpers.GlobalScale;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var available = ImGui.GetContentRegionAvail().X;
        var fittingColumns = (int)((available + gap) / (minimumWidth + gap));
        return Math.Clamp(fittingColumns, 1, CardWeights.Length);
    }

    private static string FindInPfTooltip(bool onDataCentre, bool searching, bool eligible, string ineligibleReason)
    {
        if (searching)
            return "Searching the Party Finder...";

        if (!eligible)
            return ineligibleReason;

        return onDataCentre
            ? "Find this host's Party Finder listing and open it so you can join."
            : "Only available when the event is on your current data centre.";
    }
}
