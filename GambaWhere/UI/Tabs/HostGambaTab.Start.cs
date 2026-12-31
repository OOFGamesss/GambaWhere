using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.Models;
using GambaWhere.State;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class HostGambaTab
{
    private const string PendingUploadHint =
        "Your profile picture uploads when you start, so this session may take a few seconds longer to begin.";
    private const float ActionStackWidth = 480f;

    private bool _showNewSessionForm;

    private void DrawStartCard(int sessionCount)
    {
        using var card = UiCard.Begin("start", CardStyle.Panel);
        if (!card.Success)
            return;

        if (!string.IsNullOrEmpty(_form.StatusMessage))
            UiNotice.Draw(_form.StatusMessage, Tone.Error);

        if (HasPendingImageUpload())
            UiNotice.Draw(PendingUploadHint, Tone.Warning);

        if (sessionCount > 0)
            DrawStartActionsWithBack();
        else
            DrawStartActions();
    }

    private void DrawStartActions()
    {
        using var columns = UiColumns.Begin("startActions", [1f, 1f], ActionStackWidth);
        DrawStartButton();
        columns.Next();
        DrawScheduleButton();
    }

    private void DrawStartActionsWithBack()
    {
        using var columns = UiColumns.Begin("startActionsWithBack", [0f, 1f, 1f], ActionStackWidth);
        DrawBackToSessionsButton();
        columns.Next();
        DrawStartButton();
        columns.Next();
        DrawScheduleButton();
    }

    private void DrawBackToSessionsButton()
    {
        if (!UiButton.Draw("backToSessions", FontAwesomeIcon.ArrowLeft, "Back", Variant.Secondary, ButtonSize.Large, true))
            return;

        _form.StatusMessage = null;
        _showNewSessionForm = false;
    }

    private void DrawStartButton()
    {
        var label = _form.IsStarting ? "Starting..." : "Start Session";

        using var disabled = ImRaii.Disabled(_form.IsStarting);
        if (UiButton.Draw("startSession", FontAwesomeIcon.Play, label, Variant.Success, ButtonSize.Large, true))
            TriggerStartSession();
    }

    private void DrawScheduleButton()
    {
        var label = _isScheduling ? "Scheduling..." : "Schedule Session";

        using var disabled = ImRaii.Disabled(_isScheduling);
        if (UiButton.Draw("scheduleSession", FontAwesomeIcon.CalendarPlus, label, Variant.Secondary, ButtonSize.Large, true))
            OpenScheduleForm();
    }

    private bool HasPendingImageUpload()
    {
        var profile = GetSelectedProfile();
        if (profile == null || !string.IsNullOrEmpty(profile.UploadedImageUrl))
            return false;

        return _imageService.GetProfileImagePath(profile.ImageFileName) != null;
    }

    private void TriggerStartSession()
    {
        if (!_playerInfo.IsLoggedIn)
        {
            _form.StatusMessage = "You must be logged in to start a session.";
            return;
        }

        if (_sessions.AtCapacity)
        {
            _form.StatusMessage = $"You are already hosting {HostSessions.MaxConcurrent} sessions.";
            return;
        }

        if (_form.Description.Length > 511)
        {
            _form.StatusMessage = "Description must be 511 characters or fewer.";
            return;
        }

        if (UserTextGuard.ContainsDisallowedContent(_form.Description))
        {
            _form.StatusMessage = "Description must not contain URLs or HTML.";
            return;
        }

        if (_form.AutoEndEnabled && _form.AutoEndHours == 0 && _form.AutoEndMinutes == 0)
        {
            _form.StatusMessage = "Auto end duration must be at least 1 minute.";
            return;
        }

        _form.StatusMessage = null;
        _form.IsStarting = true;

        var characterName = _playerInfo.GetCharacterName()!;
        var location = _playerInfo.GetCurrentLocation() ?? "Unknown";
        var gameType = GameTypes[_form.SelectedGameIndex];
        var venueName = _form.SelectedVenueName ?? NoVenue;
        var rulesSnapshot = ResolveRulesSnapshot(out var automaticSourceName);
        var ruleValues = automaticSourceName == null ? _form.RuleConfig?.SaveToPreset() : null;

        DateTime? autoEndAt = null;
        if (_form.AutoEndEnabled)
            autoEndAt = DateTime.UtcNow.AddHours(_form.AutoEndHours).AddMinutes(_form.AutoEndMinutes);

        var request = new PostEventRequest
        {
            CharacterName = characterName,
            Location = location,
            Game = gameType,
            Rules = rulesSnapshot,
            Description = _form.Description.Trim(),
            VenueName = venueName,
            BoosterKey = string.IsNullOrWhiteSpace(_config.BoosterKey) ? null : _config.BoosterKey.Trim()
        };

        var profile = GetSelectedProfile();
        var sentPictureHash = AttachProfile(request, profile);

        _ = Task.Run(async () =>
        {
            var (error, created) = await _sessionService.StartSessionAsync(request, autoEndAt, automaticSourceName, ruleValues);
            _form.IsStarting = false;

            if (error != null)
            {
                _form.StatusMessage = error;
                return;
            }

            _showNewSessionForm = false;

            if (profile != null && sentPictureHash != null && !string.IsNullOrEmpty(created?.ProfileImageUrl))
            {
                profile.UploadedImageUrl = created!.ProfileImageUrl;
                profile.UploadedImageHash = sentPictureHash;
                _config.Save();
            }
        });
    }

    private string? AttachProfile(PostEventRequest request, GambaProfile? profile)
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
}
