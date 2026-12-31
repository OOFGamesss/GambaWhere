using System;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using GambaWhere.Models;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class UpcomingGambaEventsTab
{
    private const string CancelPopupId = "##GambaUpcomingCancelPopup";
    private const string StartWarningPopupId = "##GambaUpcomingStartWarningPopup";

    private string? _pendingCancelId;
    private bool _openCancelRequested;
    private string? _pendingStartId;
    private bool _openStartWarningRequested;

    private void RequestCancel(ScheduledEventResponse schedule)
    {
        _pendingCancelId = schedule.Id;
        _openCancelRequested = true;
    }

    private void RequestStart(ScheduledEventResponse schedule)
    {
        var current = _currentCharacterName;

        if (!string.IsNullOrEmpty(current)
            && !string.Equals(schedule.CharacterName, current, StringComparison.Ordinal))
        {
            _pendingStartId = schedule.Id;
            _openStartWarningRequested = true;
            return;
        }

        StartNow(schedule.Id);
    }

    private void StartNow(string scheduleId)
    {
        _ = Task.Run(() => _scheduledSessions.StartNowAsync(scheduleId));
    }

    private void CancelSession(string scheduleId)
    {
        _ = Task.Run(async () =>
        {
            await _scheduledSessions.CancelAsync(scheduleId);
            TriggerRefresh();
        });
    }

    private void DeleteSeries(string scheduleId)
    {
        _ = Task.Run(async () =>
        {
            await _scheduledSessions.DeleteSeriesAsync(scheduleId);
            TriggerRefresh();
        });
    }

    private void DrawCancelDialog()
    {
        if (_openCancelRequested)
        {
            UiDialog.Open(CancelPopupId);
            _openCancelRequested = false;
        }

        using var dialog = UiDialog.Begin(CancelPopupId, closeLabel: "Keep it");
        if (!dialog.Success)
            return;

        var schedule = FindSchedule(_pendingCancelId);
        if (schedule == null)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        var isRecurring = schedule.Recurrence != ScheduleRecurrence.Once;
        var question = isRecurring
            ? "Cancel this occurrence, or the whole repeating series?"
            : "Cancel this scheduled session?";
        UiText.Draw(question, Tone.Primary, TextSize.Heading);

        var cancelLabel = isRecurring ? "This occurrence" : "Yes, cancel it";
        if (dialog.Option("cancelOne", cancelLabel))
            CancelSession(schedule.Id);

        if (isRecurring && dialog.Option("cancelSeries", "The whole series"))
            DeleteSeries(schedule.Id);
    }

    private void DrawStartWarningDialog()
    {
        if (_openStartWarningRequested)
        {
            UiDialog.Open(StartWarningPopupId);
            _openStartWarningRequested = false;
        }

        using var dialog = UiDialog.Begin(StartWarningPopupId, closeLabel: "Back");
        if (!dialog.Success)
            return;

        var schedule = FindSchedule(_pendingStartId);
        var current = _currentCharacterName;
        if (schedule == null || string.IsNullOrEmpty(current))
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        var scheduledName = EventCardRenderer.FormatDisplayName(schedule.CharacterName);
        var currentName = EventCardRenderer.FormatDisplayName(current);
        UiText.Draw($"This session was scheduled on {scheduledName}.", Tone.Primary, TextSize.Heading);
        UiNotice.Draw($"It will go live under {currentName} instead.", Tone.Error);

        if (dialog.Option("startAnyway", "Start it anyway"))
            StartNow(schedule.Id);
    }
}
