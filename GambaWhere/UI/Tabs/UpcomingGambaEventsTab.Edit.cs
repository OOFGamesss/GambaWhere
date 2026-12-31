using System;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Models;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class UpcomingGambaEventsTab
{
    private const string EditPopupId = "##GambaUpcomingEditPopup";
    private const int EditLocationMaxLength = 128;
    private const int EditDescriptionMaxLength = 511;

    private string? _editScheduleId;
    private bool _openEditRequested;
    private DateTime _editScheduledFor;
    private string _editLocation = string.Empty;
    private string _editDescription = string.Empty;
    private int _editRecurrenceIndex;
    private DateTime _editOriginalTime;
    private string _editOriginalLocation = string.Empty;
    private string _editOriginalDescription = string.Empty;
    private string _editOriginalRecurrence = ScheduleRecurrence.Once;
    private string _editError = string.Empty;
    private volatile bool _isSaving;

    private void OpenEdit(ScheduledEventResponse schedule)
    {
        _editScheduleId = schedule.Id;
        _openEditRequested = true;
        _editError = string.Empty;

        _editOriginalTime = schedule.ScheduledFor;
        _editOriginalLocation = schedule.Location;
        _editOriginalDescription = schedule.Description;
        _editOriginalRecurrence = schedule.Recurrence;

        _editScheduledFor = schedule.ScheduledFor;
        _editLocation = schedule.Location;
        _editDescription = schedule.Description;
        _editRecurrenceIndex = Math.Max(0, Array.IndexOf(ScheduleRecurrence.All, schedule.Recurrence));
    }

    private void DrawEditDialog()
    {
        if (_openEditRequested)
        {
            UiDialog.Open(EditPopupId);
            _openEditRequested = false;
        }

        using var disabled = ImRaii.Disabled(_isSaving);
        using var dialog = UiDialog.Begin(EditPopupId, "Edit Scheduled Session");
        if (!dialog.Success)
            return;

        if (_editScheduleId == null)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        UiDateTimeField.Draw("scheduledFor", "Date and Time (Server Time)", ref _editScheduledFor);
        DrawEditTextFields();
        DrawEditRecurrence();
        if (!string.IsNullOrEmpty(_editError))
            UiNotice.Draw(_editError, Tone.Error);

        var saveLabel = _isSaving ? "Saving..." : "Save Changes";
        if (UiButton.Draw("save", FontAwesomeIcon.Save, saveLabel, Variant.Primary, fill: true))
            TriggerEditSave();
    }

    private void DrawEditTextFields()
    {
        using (UiList.Begin())
        {
            UiTextField.Draw("location", "Location", ref _editLocation, EditLocationMaxLength);
            DrawCounter(_editLocation.Length, EditLocationMaxLength);
        }

        using (UiList.Begin())
        {
            UiTextField.DrawMultiline("description", "Description", ref _editDescription, EditDescriptionMaxLength);
            DrawCounter(_editDescription.Length, EditDescriptionMaxLength);
        }
    }

    private void DrawEditRecurrence()
    {
        using var combo = UiCombo.Begin("recurrence", "Repeats", ScheduleRecurrence.Labels[_editRecurrenceIndex]);
        if (!combo.Success)
            return;

        for (var i = 0; i < ScheduleRecurrence.Labels.Length; i++)
        {
            if (combo.Option(ScheduleRecurrence.Labels[i], _editRecurrenceIndex == i))
                _editRecurrenceIndex = i;
        }
    }

    private void TriggerEditSave()
    {
        var scheduleId = _editScheduleId;
        if (scheduleId == null)
            return;

        var scheduledFor = _editScheduledFor;
        var timeChanged = scheduledFor != _editOriginalTime;

        if (timeChanged && scheduledFor < DateTime.UtcNow.AddMinutes(5))
        {
            _editError = "Pick a time at least 5 minutes from now.";
            return;
        }

        if (timeChanged && scheduledFor > DateTime.UtcNow.AddDays(365))
        {
            _editError = "Pick a time within the next year.";
            return;
        }

        var location = _editLocation.Trim();
        if (location.Length == 0)
        {
            _editError = "Enter where the session will be held.";
            return;
        }

        if (UserTextGuard.ContainsDisallowedContent(location))
        {
            _editError = "Location must not contain URLs or HTML.";
            return;
        }

        var description = _editDescription.Trim();
        if (UserTextGuard.ContainsDisallowedContent(description))
        {
            _editError = "Description must not contain URLs or HTML.";
            return;
        }

        var recurrence = ScheduleRecurrence.All[_editRecurrenceIndex];

        var request = new PutScheduledEventRequest
        {
            ScheduledFor = timeChanged ? scheduledFor : null,
            Location = location == _editOriginalLocation ? null : location,
            Description = description == _editOriginalDescription ? null : description,
            Recurrence = recurrence == _editOriginalRecurrence ? null : recurrence,
        };

        if (!request.HasChanges)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        _editError = string.Empty;
        _isSaving = true;

        _ = Task.Run(async () =>
        {
            var error = await _scheduledSessions.EditAsync(scheduleId, request);
            _isSaving = false;

            if (error != null)
            {
                _editError = error;
                return;
            }

            _editScheduleId = null;
            TriggerRefresh();
        });
    }

    private static void DrawCounter(int length, int max)
    {
        var tone = length >= max ? Tone.Error : Tone.Muted;
        UiText.Draw($"{length} / {max}", tone, TextSize.Small);
    }
}
