using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Services;
using GambaWhere.State;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class HostGambaTab
{
    private const string StopAllDialog = "stopAllSessions";
    private const string TimerFormat = @"hh\:mm\:ss";
    private const int AutoEndWarningMinutes = 5;
    private const float FactStackWidth = 480f;

    private string? _stoppingEventId;

    private void DrawSessionList(IReadOnlyList<SessionState> sessions)
    {
        DrawSessionActionsCard(sessions.Count);

        for (var i = 0; i < sessions.Count; i++)
            DrawSessionCard(sessions[i]);
    }

    private void DrawSessionActionsCard(int sessionCount)
    {
        using var card = UiCard.Begin("sessionActions", CardStyle.Panel, "Active Sessions");
        if (!card.Success)
            return;

        if (!string.IsNullOrEmpty(_form.StatusMessage))
            UiNotice.Draw(_form.StatusMessage, Tone.Error);

        DrawNewSessionButton(sessionCount);

        UiWrap.BeforeButton(FontAwesomeIcon.StopCircle, "Stop All");
        if (UiButton.Draw("stopAll", FontAwesomeIcon.StopCircle, "Stop All", Variant.Danger))
            UiDialog.Open(StopAllDialog);

        UiText.Draw("Session data syncs to the server every 1 minute.", Tone.Muted);
        DrawStopAllDialog();
    }

    private void DrawNewSessionButton(int sessionCount)
    {
        var atCapacity = sessionCount >= HostSessions.MaxConcurrent;
        var label = $"New Session ({sessionCount}/{HostSessions.MaxConcurrent})";
        var tooltip = atCapacity ? $"You can host up to {HostSessions.MaxConcurrent} sessions at once." : string.Empty;

        using var disabled = ImRaii.Disabled(atCapacity || _form.IsStarting);
        if (!UiButton.Draw("newSession", FontAwesomeIcon.Plus, label, Variant.Success, tooltip: tooltip))
            return;

        _form.StatusMessage = null;
        _showNewSessionForm = true;
    }

    private void DrawStopAllDialog()
    {
        using var dialog = UiDialog.Begin(StopAllDialog, "End every active session?");
        if (dialog.Success && dialog.Option("stopThemAll", "Yes, stop them all"))
            TriggerStopAllSessions();
    }

    private void DrawSessionCard(SessionState session)
    {
        using var id = ImRaii.PushId(session.EventId);
        using var card = UiCard.Begin("session", CardStyle.Panel, SessionTitle(session));
        if (!card.Success)
            return;

        DrawSessionFacts(session);
        DrawSessionTimes(session);

        if (session.IsPaused)
            UiNotice.Draw(SessionService.BreakMessage, Tone.Warning);

        DrawActiveRules(session);

        UiDivider.Draw();
        DrawSessionControls(session);
    }

    private void DrawActiveRules(SessionState session)
    {
        var isManual = _rulesEditor.IsManual(session);
        var hasRules = session.ActiveRules is { Count: > 0 };
        if (!isManual && !hasRules)
            return;

        UiDivider.Draw();
        UiText.Draw("Game Info", Tone.Accent);

        if (isManual)
            _rulesEditor.Draw(session);
        else
            DrawRuleList(session.ActiveRules!);
    }

    private void DrawSessionControls(SessionState session)
    {
        var isStopping = _stoppingEventId == session.EventId;

        using var disabled = ImRaii.Disabled(isStopping);
        DrawPauseButton(session);

        var stopLabel = isStopping ? "Stopping..." : "Stop Session";
        UiWrap.BeforeButton(FontAwesomeIcon.Stop, stopLabel);
        if (UiButton.Draw("stop", FontAwesomeIcon.Stop, stopLabel, Variant.Danger))
            TriggerStopSession(session.EventId);
    }

    private void DrawPauseButton(SessionState session)
    {
        var icon = session.IsPaused ? FontAwesomeIcon.Play : FontAwesomeIcon.Pause;
        var label = session.IsPaused ? "Resume" : "Take a Break";
        var variant = session.IsPaused ? Variant.Success : Variant.Secondary;
        if (!UiButton.Draw("pause", icon, label, variant))
            return;

        var eventId = session.EventId;
        _ = Task.Run(() => _sessionService.TogglePauseAsync(eventId));
    }

    private void TriggerStopSession(string eventId)
    {
        _stoppingEventId = eventId;
        _ = Task.Run(async () =>
        {
            await _sessionService.StopSessionAsync(eventId);
            _stoppingEventId = null;
            _form.StatusMessage = null;
        });
    }

    private void TriggerStopAllSessions()
    {
        _form.IsStarting = true;
        _ = Task.Run(async () =>
        {
            await _sessionService.StopAllSessionsAsync();
            _form.IsStarting = false;
            _form.StatusMessage = null;
            _showNewSessionForm = false;
        });
    }

    private static void DrawSessionFacts(SessionState session)
    {
        using var columns = UiColumns.Begin("facts", [1f, 1f, 1f], FactStackWidth);
        DrawFact("Character", session.CharacterName);
        columns.Next();
        DrawFact("Game", session.GameType);
        columns.Next();
        DrawFact("Venue", session.VenueName ?? NoVenue);
    }

    private static void DrawSessionTimes(SessionState session)
    {
        using var columns = UiColumns.Begin("times", [1f, 1f, 1f], FactStackWidth);
        DrawFact("Running", session.Elapsed().ToString(TimerFormat));
        columns.Next();

        if (session.AutoEndAt.HasValue)
        {
            DrawAutoEndCountdown(session.AutoEndAt.Value);
            columns.Next();
        }

        DrawFact("Location", session.Location);
    }

    private static void DrawAutoEndCountdown(DateTime autoEndAt)
    {
        const string label = "Auto End";
        var remaining = autoEndAt - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            DrawFact(label, "Ending...", Tone.Error);
            return;
        }

        var isEndingSoon = remaining.TotalMinutes <= AutoEndWarningMinutes;
        DrawFact(label, remaining.ToString(TimerFormat), isEndingSoon ? Tone.Warning : Tone.Primary);
    }

    private static string SessionTitle(SessionState session)
    {
        if (string.IsNullOrEmpty(session.VenueName) || session.VenueName == NoVenue)
            return session.GameType;

        return $"{session.GameType} at {session.VenueName}";
    }
}
