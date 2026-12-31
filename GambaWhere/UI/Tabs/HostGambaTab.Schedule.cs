using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.Models;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class HostGambaTab
{
    private const string ScheduledConfirmDialog = "sessionScheduled";
    private const int ScheduleLocationMaxLength = 128;
    private const int ScheduleScrollFrameCount = 6;
    private const int OccurrencesShown = 3;

    private static readonly UiTableColumn[] OccurrenceColumns =
    [
        UiTableColumn.Fixed("", 56f),
        UiTableColumn.Stretch("Server Time"),
        UiTableColumn.Stretch("Local Time"),
    ];

    private DateTime _scheduleStartsAt = DateTime.UtcNow;
    private string _scheduleLocation = string.Empty;
    private int _scheduleRecurrenceIndex;
    private volatile bool _isScheduling;
    private string _scheduleError = string.Empty;
    private DateTime _scheduledConfirmFor;
    private string _scheduledConfirmGame = string.Empty;
    private string _scheduledConfirmVenue = string.Empty;
    private volatile bool _openScheduledConfirm;
    private volatile bool _showScheduleForm;
    private int _scheduleScrollFrames;

    private void OpenScheduleForm()
    {
        var now = DateTime.UtcNow;
        _scheduleStartsAt = ServerTime.ToUtc(now.Year, now.Month, now.Day, now.Hour, now.Minute);
        _scheduleLocation = _playerInfo.GetCurrentLocation() ?? string.Empty;
        if (_scheduleLocation.Length > ScheduleLocationMaxLength)
            _scheduleLocation = _scheduleLocation[..ScheduleLocationMaxLength];

        _scheduleRecurrenceIndex = 0;
        _scheduleError = string.Empty;
        _form.StatusMessage = null;
        _showScheduleForm = true;
        _scheduleScrollFrames = ScheduleScrollFrameCount;
    }

    private void CloseScheduleForm()
    {
        _scheduleError = string.Empty;
        _showScheduleForm = false;
    }

    private void DrawScheduleForm()
    {
        DrawSetupAndPresets();
        DrawRulesCard();
        DrawScheduleDetailsCard();
        DrawScheduleWhenCard();
        DrawScheduleConfirmCard();
        ScrollToScheduleEnd();
    }

    private void ScrollToScheduleEnd()
    {
        if (_scheduleScrollFrames <= 0)
            return;

        _scheduleScrollFrames--;
        ImGui.SetScrollY(ImGui.GetScrollMaxY());
    }

    private void DrawScheduleDetailsCard()
    {
        using var card = UiCard.Begin("scheduleDetails", CardStyle.Panel, "Session Details");
        if (card.Success)
            DrawDescriptionField();
    }

    private void DrawScheduleWhenCard()
    {
        using var card = UiCard.Begin("scheduleWhen", CardStyle.Panel, "When and Where");
        if (!card.Success)
            return;

        UiDateTimeField.Draw("scheduleTime", "Date and Time (Server Time)", ref _scheduleStartsAt);
        UiDivider.Draw();
        DrawScheduleLocationField();
        UiDivider.Draw();
        DrawRecurrencePicker();
        DrawRecurrencePreview();
    }

    private void DrawScheduleLocationField()
    {
        UiTextField.Draw("scheduleLocation", "Location", ref _scheduleLocation, ScheduleLocationMaxLength);

        var length = _scheduleLocation.Length;
        DrawCharacterCount($"{length} / {ScheduleLocationMaxLength}", length >= ScheduleLocationMaxLength);
    }

    private void DrawRecurrencePicker()
    {
        var selected = _scheduleRecurrenceIndex;
        using var segments = UiSegments.Begin("recurrence", "Repeats");

        for (var i = 0; i < ScheduleRecurrence.Labels.Length; i++)
        {
            if (segments.Option(ScheduleRecurrence.Labels[i], i == selected))
                _scheduleRecurrenceIndex = i;
        }
    }

    private void DrawRecurrencePreview()
    {
        var recurrence = ScheduleRecurrence.All[_scheduleRecurrenceIndex];
        var first = _scheduleStartsAt;

        if (recurrence == ScheduleRecurrence.Once)
        {
            UiText.Draw("Runs once, then disappears.", Tone.Muted, TextSize.Small);
            return;
        }

        var day = recurrence == ScheduleRecurrence.MonthlyDate
            ? first.Day
            : ScheduleRecurrence.MondayBased(first);
        var week = recurrence == ScheduleRecurrence.MonthlyWeekday ? WeekOfMonth(first) : (int?)null;

        UiText.Draw(ScheduleRecurrence.Describe(recurrence, first, day, week), Tone.Muted, TextSize.Small);
        DrawOccurrences(first, recurrence, day, week);
    }

    private void DrawScheduleConfirmCard()
    {
        using var card = UiCard.Begin("scheduleConfirm", CardStyle.Panel);
        if (!card.Success)
            return;

        if (!string.IsNullOrEmpty(_scheduleError))
            UiNotice.Draw(_scheduleError, Tone.Error);

        using var disabled = ImRaii.Disabled(_isScheduling);
        using var columns = UiColumns.Begin("scheduleActions", [0f, 1f], ActionStackWidth);
        if (UiButton.Draw("scheduleBack", FontAwesomeIcon.ArrowLeft, "Back", Variant.Secondary, ButtonSize.Large, true))
            CloseScheduleForm();

        columns.Next();
        var label = _isScheduling ? "Scheduling..." : "Confirm Schedule";
        if (UiButton.Draw("scheduleConfirmButton", FontAwesomeIcon.CalendarPlus, label, Variant.Success, ButtonSize.Large, true))
            TriggerScheduleSession();
    }

    private void DrawScheduledConfirmDialog()
    {
        if (_openScheduledConfirm)
        {
            UiDialog.Open(ScheduledConfirmDialog);
            _openScheduledConfirm = false;
        }

        using var dialog = UiDialog.Begin(ScheduledConfirmDialog, "Session Scheduled", "Your session is booked in.", "OK");
        if (!dialog.Success)
            return;

        DrawFact("Starts", ServerTime.FormatServerTimeWithLocal(_scheduledConfirmFor));
        DrawFact("Game", _scheduledConfirmGame);
        DrawFact("Venue", _scheduledConfirmVenue);
    }

    private void TriggerScheduleSession()
    {
        if (!_playerInfo.IsLoggedIn)
        {
            _scheduleError = "You must be logged in to schedule a session.";
            return;
        }

        var scheduledFor = _scheduleStartsAt;
        if (scheduledFor < DateTime.UtcNow.AddMinutes(5))
        {
            _scheduleError = "Pick a time at least 5 minutes from now.";
            return;
        }

        if (scheduledFor > DateTime.UtcNow.AddDays(365))
        {
            _scheduleError = "Pick a time within the next year.";
            return;
        }

        var location = _scheduleLocation.Trim();
        if (location.Length == 0)
        {
            _scheduleError = "Enter where the session will be held.";
            return;
        }

        if (UserTextGuard.ContainsDisallowedContent(location))
        {
            _scheduleError = "Location must not contain URLs or HTML.";
            return;
        }

        if (_form.Description.Length > 511)
        {
            _scheduleError = "Description must be 511 characters or fewer.";
            return;
        }

        if (UserTextGuard.ContainsDisallowedContent(_form.Description))
        {
            _scheduleError = "Description must not contain URLs or HTML.";
            return;
        }

        _scheduleError = string.Empty;
        _isScheduling = true;

        ResolveRuleSource(out var automaticSourceName, out var presetName);

        var request = new PostScheduledEventRequest
        {
            CharacterName = _playerInfo.GetCharacterName()!,
            ScheduledFor = scheduledFor,
            Location = location,
            Game = GameTypes[_form.SelectedGameIndex],
            Description = _form.Description.Trim(),
            VenueName = _form.SelectedVenueName ?? NoVenue,
            Recurrence = ScheduleRecurrence.All[_scheduleRecurrenceIndex],
            DataCentre = _playerInfo.GetCurrentDataCentre(),
            World = _playerInfo.GetCurrentWorld(),
            BoosterKey = string.IsNullOrWhiteSpace(_config.BoosterKey) ? null : _config.BoosterKey.Trim()
        };

        var profile = GetSelectedProfile();
        var sentPictureHash = AttachProfileToSchedule(request, profile);

        _ = Task.Run(async () =>
        {
            var error = await _scheduledSessions.ScheduleAsync(request, automaticSourceName, presetName, profile?.Id, sentPictureHash);
            _isScheduling = false;

            if (error != null)
            {
                _scheduleError = error;
                return;
            }

            _scheduleError = string.Empty;
            _scheduledConfirmFor = scheduledFor;
            _scheduledConfirmGame = request.Game;
            _scheduledConfirmVenue = request.VenueName;
            _openScheduledConfirm = true;
            _showScheduleForm = false;
        });
    }

    private string? AttachProfileToSchedule(PostScheduledEventRequest request, GambaProfile? profile)
    {
        if (profile == null)
            return null;

        request.Bio = string.IsNullOrWhiteSpace(profile.Bio) ? null : profile.Bio.Trim();
        request.PreferredGames = new List<string>(profile.PreferredGames);
        request.BorderStyle = profile.BorderStyle;
        request.CardEffectStyle = profile.CardEffectStyle;

        var path = _imageService.GetProfileImagePath(profile.ImageFileName);
        if (path == null || !_imageService.TryEncodeProfileImage(path, out var b64, out var hash))
            return null;

        if (!string.IsNullOrEmpty(profile.UploadedImageUrl) && profile.UploadedImageHash == hash)
        {
            request.ProfileImageUrl = profile.UploadedImageUrl;
            return null;
        }

        request.ProfilePictureB64 = b64;
        return hash;
    }

    private static void DrawOccurrences(DateTime first, string recurrence, int day, int? week)
    {
        using var table = UiTable.Begin("occurrences", OccurrenceColumns);
        if (!table.Success)
            return;

        DrawOccurrenceRow(table, "first", "First", first);

        var next = first;
        for (var i = 0; i < OccurrencesShown; i++)
        {
            next = NextOccurrence(next, recurrence, day, week);
            DrawOccurrenceRow(table, $"next{i}", i == 0 ? "Then" : string.Empty, next);
        }
    }

    private static void DrawOccurrenceRow(in UiTable.Scope table, string id, string label, DateTime occurrence)
    {
        using var row = table.Row(id);
        row.Text(label, Tone.Muted);
        row.Text(ServerTime.FormatServerTimeShort(occurrence), Tone.Primary);
        row.Text(ServerTime.FormatLocalDateTime(occurrence), Tone.Primary);
    }

    private static int WeekOfMonth(DateTime moment) =>
        moment.Day + 7 > ServerTime.DaysInMonth(moment.Year, moment.Month)
            ? 5
            : (moment.Day - 1) / 7 + 1;

    private static DateTime NextOccurrence(DateTime current, string recurrence, int day, int? week)
    {
        switch (recurrence)
        {
            case ScheduleRecurrence.Weekly:
                return current.AddDays(7);
            case ScheduleRecurrence.Fortnightly:
                return current.AddDays(14);
            case ScheduleRecurrence.MonthlyDate:
            {
                var start = new DateTime(current.Year, current.Month, 1, current.Hour, current.Minute, 0, DateTimeKind.Utc).AddMonths(1);
                return start.AddDays(Math.Min(day, ServerTime.DaysInMonth(start.Year, start.Month)) - 1);
            }
            case ScheduleRecurrence.MonthlyWeekday:
            {
                var start = new DateTime(current.Year, current.Month, 1, current.Hour, current.Minute, 0, DateTimeKind.Utc).AddMonths(1);
                var daysInMonth = ServerTime.DaysInMonth(start.Year, start.Month);
                var offset = (day - ScheduleRecurrence.MondayBased(start) + 7) % 7;
                var target = week is 5
                    ? 1 + offset + 7 * ((daysInMonth - 1 - offset) / 7)
                    : 1 + offset + 7 * ((week ?? 1) - 1);
                return start.AddDays(Math.Min(target, daysInMonth) - 1);
            }
            default:
                return current;
        }
    }
}
