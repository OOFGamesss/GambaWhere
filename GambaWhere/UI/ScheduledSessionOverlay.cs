using System;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using GambaWhere.Config;
using GambaWhere.Models;
using GambaWhere.Services;
using GambaWhere.UI.Components;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI;

public class ScheduledSessionOverlay : UiWindow, IDisposable
{
    private const string CancelPopupId = "##gw_sched_cancel_confirm";
    private const float DefaultRightInset = 24f;
    private const float DefaultTopInset = 60f;
    private const float PanelWidth = 320f;
    private const float ShellPadding = 6f;
    private const float CardRounding = 10f;
    private const float CardBorderThickness = 1.5f;
    private const float MovingOpacity = 0.6f;

    private readonly ScheduledSessionService _scheduledSessions;
    private readonly Configuration _config;

    private Vector2 _trackedPos;
    private Vector2 _currentWindowSize = new(PanelWidth, 140f);
    private bool _pendingReset;
    private Vector2 _pendingResetPos;
    private int _pushedStyleVars;
    private int _pushedStyleColours;
    private string? _confirmCancelId;
    private bool _openCancelConfirmRequested;

    public ScheduledSessionOverlay(ScheduledSessionService scheduledSessions, Configuration config)
        : base("##GambaWhereScheduledReminder",
               ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize |
               ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoScrollbar |
               ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings)
    {
        _scheduledSessions = scheduledSessions;
        _config = config;

        RespectCloseHotkey = false;
        PositionCondition = ImGuiCond.Always;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(PanelWidth + (ShellPadding * 2f), 0f),
            MaximumSize = new Vector2(PanelWidth + (ShellPadding * 2f), float.MaxValue),
        };
    }

    public bool IsMoving { get; private set; }

    public void EnterMoveMode() => IsMoving = true;

    public void ExitMoveMode()
    {
        IsMoving = false;
        _config.ScheduledOverlayX = _trackedPos.X;
        _config.ScheduledOverlayY = _trackedPos.Y;
        _config.Save();
    }

    public void ResetPosition()
    {
        var corner = DefaultCorner();

        _pendingResetPos = corner;
        _pendingReset = true;

        _config.ScheduledOverlayX = corner.X;
        _config.ScheduledOverlayY = corner.Y;
        _config.Save();
    }

    public override void PreDraw()
    {
        base.PreDraw();

        _pushedStyleVars = 0;
        _pushedStyleColours = 0;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 10f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(ShellPadding, ShellPadding) * ImGuiHelpers.GlobalScale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        _pushedStyleVars = 3;

        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        _pushedStyleColours = 1;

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
            Position = SavedOrDefaultPosition();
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

        var due = _scheduledSessions.Due();

        using (ImRaii.PushStyle(ImGuiStyleVar.DisabledAlpha, MovingOpacity))
        using (ImRaii.Disabled(IsMoving))
        {
            if (due.Count == 0)
                DrawPreview();

            foreach (var session in due)
                DrawDueSession(session);
        }

        DrawCancelConfirmPopup();
    }

    private Vector2 DefaultCorner()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var viewportPos = ImGuiHelpers.MainViewport.Pos;
        var viewportSize = ImGuiHelpers.MainViewport.Size;
        var width = Math.Max(_currentWindowSize.X, PanelWidth * scale);

        return new Vector2(
            viewportPos.X + viewportSize.X - width - DefaultRightInset * scale,
            viewportPos.Y + DefaultTopInset * scale);
    }

    private Vector2 SavedOrDefaultPosition() =>
        _config.ScheduledOverlayX < 0f || _config.ScheduledOverlayY < 0f
            ? DefaultCorner()
            : new Vector2(_config.ScheduledOverlayX, _config.ScheduledOverlayY);

    private void DrawDueSession(ScheduledSessionSnapshot session)
    {
        using var card = UiCard.Begin(session.Id, CardStyle.Compact);
        if (!card.Success)
            return;

        var gameType = session.GameType ?? string.Empty;
        var (_, accent) = EventCardRenderer.GetGameTypeColors(gameType);
        DrawAccentBorder(accent);
        DrawSessionDetails(session, accent);
        DrawSessionButtons(session.Id);
    }

    private void DrawSessionButtons(string sessionId)
    {
        if (UiButton.Draw("start", FontAwesomeIcon.Play, "Start Now", Variant.Success))
            _ = Task.Run(() => _scheduledSessions.StartNowAsync(sessionId));

        ImGui.SameLine();
        if (UiButton.Draw("cancel", FontAwesomeIcon.Times, "Cancel", Variant.Danger))
        {
            _confirmCancelId = sessionId;
            _openCancelConfirmRequested = true;
        }

        ImGui.SameLine();
        if (UiIconButton.Draw("dismiss", FontAwesomeIcon.EyeSlash, "Dismiss: hide this reminder without changing the schedule."))
            _scheduledSessions.Dismiss(sessionId);
    }

    private void DrawCancelConfirmPopup()
    {
        if (_openCancelConfirmRequested)
        {
            ImGui.OpenPopup(CancelPopupId);
            _openCancelConfirmRequested = false;
        }

        using var popup = ImRaii.Popup(CancelPopupId, ImGuiWindowFlags.AlwaysAutoResize);
        if (!popup.Success)
        {
            _confirmCancelId = null;
            return;
        }

        var sessionId = _confirmCancelId;
        if (sessionId == null)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        ImGui.TextUnformatted("Cancel this session?");
        ImGui.TextDisabled("A repeating session moves to its next slot. A one off is removed.");

        if (UiButton.Draw("yes", FontAwesomeIcon.Check, "Yes, cancel it", Variant.Danger))
        {
            _ = Task.Run(() => _scheduledSessions.CancelAsync(sessionId));
            _confirmCancelId = null;
            ImGui.CloseCurrentPopup();
        }

        ImGui.SameLine();
        if (UiButton.Draw("keep", FontAwesomeIcon.ArrowLeft, "Keep it", Variant.Secondary))
        {
            _confirmCancelId = null;
            ImGui.CloseCurrentPopup();
        }
    }

    private static void DrawPreview()
    {
        using var card = UiCard.Begin("preview", CardStyle.Compact);
        if (!card.Success)
            return;

        using var list = UiList.Begin();
        UiText.Draw("Example Game is due", Tone.Accent);
        UiText.Draw("Sat 1 Jan, 20:00 ST  in 15m", Tone.Highlight);
        UiText.Draw("The Goblet, Ward 12 Plot 30", Tone.Muted, TextSize.Small);
    }

    private static void DrawAccentBorder(Vector4 accent)
    {
        var min = ImGui.GetWindowPos();
        var max = min + ImGui.GetWindowSize();
        var scale = ImGuiHelpers.GlobalScale;
        var colour = ImGui.GetColorU32(accent);

        using var clip = ImRaii.PushClipRect(min, max, false);
        ImGui.GetWindowDrawList().AddRect(min, max, colour, CardRounding * scale, ImDrawFlags.None, CardBorderThickness * scale);
    }

    private static void DrawSessionDetails(ScheduledSessionSnapshot session, Vector4 accent)
    {
        using var list = UiList.Begin();

        using (ImRaii.PushColor(ImGuiCol.Text, accent))
            ImGui.TextUnformatted($"{session.GameType ?? "Session"} is due");

        var hasVenue = !string.IsNullOrWhiteSpace(session.VenueName) && session.VenueName != "No Venue";
        if (hasVenue)
            UiText.Draw($"@ {session.VenueName}", Tone.Muted);

        var startTime = ServerTime.FormatServerTime(session.ScheduledForUtc);
        var countdown = ServerTime.FormatCountdown(session.ScheduledForUtc);
        UiText.Draw($"{startTime}  {countdown}", Tone.Highlight);

        DrawRecurrenceLine(session);

        if (!string.IsNullOrWhiteSpace(session.Location))
            UiText.Draw(session.Location, Tone.Muted, TextSize.Small);
    }

    private static void DrawRecurrenceLine(ScheduledSessionSnapshot session)
    {
        var isRepeating = session.Recurrence != ScheduleRecurrence.Once;
        var icon = isRepeating ? FontAwesomeIcon.Sync : FontAwesomeIcon.CalendarAlt;
        var text = ScheduleRecurrence.Describe(
            session.Recurrence, session.ScheduledForUtc, session.RecurrenceDay, session.RecurrenceWeek);

        using (ImRaii.PushFont(UiBuilder.IconFont))
            ImGui.TextDisabled(icon.ToIconString());

        ImGui.SameLine(0f, ImGui.GetStyle().ItemInnerSpacing.X);
        UiText.Draw(text, Tone.Muted);
    }

    public void Dispose() { }
}
