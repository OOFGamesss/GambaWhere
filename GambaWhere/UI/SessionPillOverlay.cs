using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using GambaWhere.Config;
using GambaWhere.Services;
using GambaWhere.State;
using GambaWhere.UI.Components;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI;

public class SessionPillOverlay : UiWindow, IDisposable
{
    private const string StopPopupId = "##GWStopConfirm";
    private const string CancelLabel = "Cancel";
    private const string TimerFormat = @"hh\:mm\:ss";
    private const float MovingOpacity = 0.6f;
    private const float EditorWidth = 440f;

    private static readonly Vector2 CompactSpacing = new(8f, 4f);

    private readonly HostSessions _sessions;
    private readonly Configuration _config;
    private readonly SessionService _sessionService;
    private readonly SessionRulesEditor _rulesEditor;

    private Vector2 _trackedPos;
    private Vector2 _currentWindowSize = new(320f, 36f);
    private bool _pendingReset;
    private Vector2 _pendingResetPos;
    private int _pushedStyleVars;
    private int _pushedStyleColours;
    private bool _expanded;
    private string? _editingEventId;
    private string? _shownEditorId;

    public SessionPillOverlay(
        HostSessions sessions,
        Configuration config,
        SessionService sessionService,
        SessionRulesEditor rulesEditor)
        : base("##GambaWherePill",
               ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize |
               ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoScrollbar |
               ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings)
    {
        _sessions = sessions;
        _config = config;
        _sessionService = sessionService;
        _rulesEditor = rulesEditor;

        RespectCloseHotkey = false;
        Position = new Vector2(_config.PillPositionX, _config.PillPositionY);
        PositionCondition = ImGuiCond.Always;
    }

    public bool IsMoving { get; private set; }

    private Vector2 SavedPosition => new(_config.PillPositionX, _config.PillPositionY);

    public void EnterMoveMode()
    {
        IsMoving = true;
        _pendingResetPos = SavedPosition;
        _pendingReset = true;
    }

    public void ExitMoveMode()
    {
        IsMoving = false;
        _config.PillPositionX = _trackedPos.X;
        _config.PillPositionY = _trackedPos.Y;
        _config.Save();
    }

    public void ResetPosition()
    {
        var display = ImGui.GetIO().DisplaySize;
        var centre = (display - _currentWindowSize) / 2f;

        _pendingResetPos = centre;
        _pendingReset = true;

        _config.PillPositionX = centre.X;
        _config.PillPositionY = centre.Y;
        _config.Save();
    }

    public override void PreDraw()
    {
        base.PreDraw();

        _pushedStyleVars = 0;
        _pushedStyleColours = 0;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 20f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14f, 8f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 2f);
        _pushedStyleVars = 3;

        var primary = _sessions.Primary();
        var borderColour = GameTypeColours.PillBorderForGame(primary?.GameType);

        ImGui.PushStyleColor(ImGuiCol.Border, borderColour);
        _pushedStyleColours = 1;

        _shownEditorId = FindShownEditor();
        SizeConstraints = _shownEditorId != null ? EditorSizeConstraints() : null;

        if (_pendingReset)
        {
            Flags &= ~ImGuiWindowFlags.NoMove;
            Position = _pendingResetPos;
            PositionCondition = ImGuiCond.Always;
            _trackedPos = _pendingResetPos;
            _pendingReset = false;
        }
        else if (IsMoving)
        {
            Flags &= ~ImGuiWindowFlags.NoMove;
            Position = null;
        }
        else
        {
            Flags |= ImGuiWindowFlags.NoMove;
            Position = VisiblePosition();
            PositionCondition = ImGuiCond.Always;
        }
    }

    public override void PostDraw()
    {
        if (_pushedStyleColours > 0)
            ImGui.PopStyleColor(_pushedStyleColours);

        if (_pushedStyleVars > 0)
            ImGui.PopStyleVar(_pushedStyleVars);

        base.PostDraw();
    }

    protected override void DrawContents()
    {
        ImGui.SetCursorPos(ImGui.GetCursorStartPos());
        _trackedPos = ImGui.GetWindowPos();
        _currentWindowSize = ImGui.GetWindowSize();

        var sessions = _sessions.Snapshot();

        using (ImRaii.PushStyle(ImGuiStyleVar.DisabledAlpha, MovingOpacity))
        using (ImRaii.Disabled(IsMoving))
        {
            DrawBar(sessions);

            if (sessions.Count == 1)
                DrawSingleEditor(sessions[0]);
            else if (sessions.Count > 1 && _expanded)
                DrawSessionRows(sessions);
        }

        DrawStopConfirmPopup();
    }

    private string? FindShownEditor()
    {
        if (IsMoving || _editingEventId == null)
            return null;

        var isListHidden = _sessions.Count > 1 && !_expanded;
        if (isListHidden)
            return null;

        var session = _sessions.Find(_editingEventId);
        if (session == null || !_rulesEditor.HasFields(session))
            return null;

        return _editingEventId;
    }

    private Vector2 VisiblePosition()
    {
        var saved = SavedPosition;
        if (_shownEditorId == null)
            return saved;

        var screenMin = ImGuiHelpers.MainViewport.Pos;
        var screenMax = screenMin + ImGuiHelpers.MainViewport.Size;
        if (!IsInside(saved, screenMin, screenMax))
            return saved;

        var lastPosition = screenMax - _currentWindowSize;
        var fitted = Vector2.Min(saved, lastPosition);
        return Vector2.Max(fitted, screenMin);
    }

    private void DrawBar(IReadOnlyList<SessionState> sessions)
    {
        var primary = _sessions.Primary();
        using var spacing = PushCompactSpacing();

        UiIconButton.AlignTextToSmall();
        DrawTimer(primary);
        DrawGap();
        DrawSummaryLabel(sessions, primary);
        DrawGap();

        if (sessions.Count > 1)
        {
            DrawExpandButton();
        }
        else
        {
            DrawEditButton(primary);
            DrawPauseButton(primary);
        }

        ImGui.SameLine();
        DrawStopAllButton(sessions.Count);
    }

    private void DrawExpandButton()
    {
        var icon = _expanded ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown;
        var tooltip = _expanded ? "Hide games" : "Show games";
        if (UiIconButton.DrawSmall("expand", icon, tooltip))
            _expanded = !_expanded;
    }

    private void DrawEditButton(SessionState? session)
    {
        if (session == null || !_rulesEditor.HasFields(session))
            return;

        var isOpen = session.EventId == _editingEventId;
        var tooltip = isOpen ? "Hide rules" : "Edit rules";
        var variant = isOpen ? Variant.Primary : Variant.Secondary;
        if (UiIconButton.DrawSmall("edit", FontAwesomeIcon.Pen, tooltip, variant))
            _editingEventId = isOpen ? null : session.EventId;

        ImGui.SameLine();
    }

    private void DrawPauseButton(SessionState? session)
    {
        var isPaused = session is { IsPaused: true };
        var icon = isPaused ? FontAwesomeIcon.Play : FontAwesomeIcon.Pause;
        var tooltip = isPaused ? "Resume" : "Take a break";
        var variant = isPaused ? Variant.Success : Variant.Secondary;
        if (!UiIconButton.DrawSmall("pause", icon, tooltip, variant) || session == null)
            return;

        var eventId = session.EventId;
        _ = Task.Run(() => _sessionService.TogglePauseAsync(eventId));
    }

    private void DrawStopAllButton(int sessionCount)
    {
        var tooltip = sessionCount > 1 ? "Stop all sessions" : "Stop session";
        if (UiIconButton.DrawSmall("stop", FontAwesomeIcon.Stop, tooltip, Variant.Danger))
            ImGui.OpenPopup(StopPopupId);
    }

    private void DrawSingleEditor(SessionState session)
    {
        if (session.EventId != _shownEditorId)
            return;

        ImGui.Separator();
        _rulesEditor.Draw(session);
    }

    private void DrawSessionRows(IReadOnlyList<SessionState> sessions)
    {
        using (PushCompactSpacing())
            ImGui.Separator();

        for (var i = 0; i < sessions.Count; i++)
        {
            var session = sessions[i];
            using var id = ImRaii.PushId(session.EventId);
            DrawSessionRow(session);

            if (session.EventId != _shownEditorId)
                continue;

            using (PushCompactSpacing())
                ImGui.Spacing();

            _rulesEditor.Draw(session);

            var isLast = i == sessions.Count - 1;
            if (!isLast)
                ImGui.Separator();
        }
    }

    private void DrawSessionRow(SessionState session)
    {
        using var spacing = PushCompactSpacing();

        UiIconButton.AlignTextToSmall();
        ImGui.TextUnformatted(session.Elapsed().ToString(TimerFormat));
        DrawGap();

        if (session.IsPaused)
            ImGui.TextDisabled(session.GameType);
        else
            ImGui.TextUnformatted(session.GameType);

        ImGui.SameLine();
        DrawEditButton(session);
        DrawPauseButton(session);
        ImGui.SameLine();
        DrawStopButton(session);
    }

    private void DrawStopButton(SessionState session)
    {
        if (!UiIconButton.DrawSmall("stop", FontAwesomeIcon.Stop, "Stop session", Variant.Danger))
            return;

        var eventId = session.EventId;
        _ = Task.Run(() => _sessionService.StopSessionAsync(eventId));
    }

    private void DrawStopConfirmPopup()
    {
        using var popup = ImRaii.Popup(StopPopupId);
        if (!popup.Success)
            return;

        var count = _sessions.Count;
        var question = count > 1 ? $"End all {count} sessions?" : "End the current session?";
        var stopLabel = count > 1 ? "Yes, stop them all" : "Yes, stop session";
        ReserveButtonRow(stopLabel);
        ImGui.TextUnformatted(question);

        if (UiButton.Draw("yes", FontAwesomeIcon.Check, stopLabel, Variant.Danger))
        {
            _ = Task.Run(() => _sessionService.StopAllSessionsAsync());
            ImGui.CloseCurrentPopup();
        }

        ImGui.SameLine();
        if (UiButton.Draw("cancel", FontAwesomeIcon.Times, CancelLabel, Variant.Secondary))
            ImGui.CloseCurrentPopup();
    }

    private static WindowSizeConstraints EditorSizeConstraints() => new()
    {
        MinimumSize = new Vector2(EditorWidth, 0f),
        MaximumSize = new Vector2(EditorWidth, float.MaxValue),
    };

    private static bool IsInside(Vector2 point, Vector2 min, Vector2 max)
    {
        var isInsideWidth = point.X >= min.X && point.X < max.X;
        var isInsideHeight = point.Y >= min.Y && point.Y < max.Y;
        return isInsideWidth && isInsideHeight;
    }

    private static IDisposable PushCompactSpacing() =>
        ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, CompactSpacing * ImGuiHelpers.GlobalScale);

    private static void DrawGap()
    {
        ImGui.SameLine();
        ImGui.TextDisabled("|");
        ImGui.SameLine();
    }

    private static void DrawTimer(SessionState? primary)
    {
        if (primary == null)
        {
            ImGui.TextUnformatted(TimeSpan.Zero.ToString(TimerFormat));
            return;
        }

        if (primary.AutoEndAt.HasValue)
        {
            var remaining = primary.AutoEndAt.Value - DateTime.UtcNow;
            if (remaining < TimeSpan.Zero)
                remaining = TimeSpan.Zero;

            ImGui.TextUnformatted(remaining.ToString(TimerFormat));
            return;
        }

        ImGui.TextUnformatted(primary.Elapsed().ToString(TimerFormat));
    }

    private static void DrawSummaryLabel(IReadOnlyList<SessionState> sessions, SessionState? primary)
    {
        var label = sessions.Count switch
        {
            0 => "Hosting Example Game",
            1 => $"Hosting {primary!.GameType}",
            _ => $"Hosting {sessions.Count} Games"
        };

        ImGui.TextUnformatted(label);
    }

    private static void ReserveButtonRow(string stopLabel)
    {
        var stopWidth = UiButton.MeasureWidth(FontAwesomeIcon.Check, stopLabel, ButtonSize.Normal);
        var cancelWidth = UiButton.MeasureWidth(FontAwesomeIcon.Times, CancelLabel, ButtonSize.Normal);
        var width = ((stopWidth + cancelWidth) * ImGuiHelpers.GlobalScale) + ImGui.GetStyle().ItemSpacing.X;
        var start = ImGui.GetCursorPos();
        ImGui.Dummy(new Vector2(width, 0f));
        ImGui.SetCursorPos(start);
    }

    public void Dispose() { }
}
