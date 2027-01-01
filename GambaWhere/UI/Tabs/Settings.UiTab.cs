using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class SettingsTab
{
    private const float LeadMinutesStep = 5f;
    private const float MaximumLeadMinutes = 120f;

    private readonly HashSet<string> _minimapGames = [];

    public void DrawUiSection()
    {
        using (var columns = UiColumns.Begin("overlays", [1f, 1f]))
        {
            DrawPillOverlaySettings();
            columns.Next();
            DrawScheduledOverlaySettings();
        }

        DrawNearbyGamesSettings();
        DrawMinimapHostSettings();
        DrawThemeColours();
    }

    private void DrawPillOverlaySettings()
    {
        using var card = UiCard.Begin("pill", CardStyle.Panel, "Session Overlay Pill", stretch: true);
        if (!card.Success)
            return;

        var enabled = _config.PillOverlayEnabled;
        const string tooltip = "Displays a floating pill showing the session timer, game name, and session controls while a session is active. Its pencil button opens the manual rules so you can edit them there.";
        if (UiCheckbox.Draw("enabled", "Show overlay pill during active sessions", ref enabled, tooltip))
        {
            _config.PillOverlayEnabled = enabled;
            _config.Save();
        }

        using var footer = card.BeginFooter();
        using var disabled = ImRaii.Disabled(!_config.PillOverlayEnabled);
        if (_pillOverlay.IsMoving)
            DrawPillMoveControls();
        else if (UiButton.Draw("move", FontAwesomeIcon.ArrowsUpDownLeftRight, "Move Pill", Variant.Secondary, tooltip: "Drag the overlay to reposition it, then return here to lock it in place."))
            _pillOverlay.EnterMoveMode();
    }

    private void DrawPillMoveControls()
    {
        if (UiButton.Draw("lock", FontAwesomeIcon.Lock, "Lock Pill in Place", Variant.Primary, tooltip: "Click to lock the overlay at its current position."))
            _pillOverlay.ExitMoveMode();

        const string resetLabel = "Reset Pill Position";
        UiWrap.BeforeButton(FontAwesomeIcon.Undo, resetLabel);
        if (UiButton.Draw("reset", FontAwesomeIcon.Undo, resetLabel, Variant.Secondary, tooltip: "Snaps the overlay to the centre of your screen."))
            _pillOverlay.ResetPosition();
    }

    private void DrawScheduledOverlaySettings()
    {
        using var card = UiCard.Begin("reminder", CardStyle.Panel, "Scheduled Session Reminder", stretch: true);
        if (!card.Success)
            return;

        var enabled = _config.ScheduledOverlayEnabled;
        const string tooltip = "Shows a panel near the top right with the session details and buttons to start it now or cancel it.";
        if (UiCheckbox.Draw("enabled", "Remind me when one of my scheduled sessions is due", ref enabled, tooltip))
        {
            _config.ScheduledOverlayEnabled = enabled;
            _config.Save();
        }

        using var disabled = ImRaii.Disabled(!_config.ScheduledOverlayEnabled);
        DrawLeadMinutes();

        using var footer = card.BeginFooter();
        if (_scheduledOverlay.IsMoving)
            DrawReminderMoveControls();
        else if (UiButton.Draw("move", FontAwesomeIcon.ArrowsUpDownLeftRight, "Move Reminder", Variant.Secondary, tooltip: "Drag the reminder to reposition it, then return here to lock it in place."))
            _scheduledOverlay.EnterMoveMode();
    }

    private void DrawLeadMinutes()
    {
        var minutes = (float)_config.ScheduledLeadMinutes;
        if (!UiNumberField.Draw("lead", "Show it this many minutes before the session starts", ref minutes, 0f, MaximumLeadMinutes, LeadMinutesStep, 0))
            return;

        _config.ScheduledLeadMinutes = (int)minutes;
        _config.Save();
    }

    private void DrawReminderMoveControls()
    {
        if (UiButton.Draw("lock", FontAwesomeIcon.Lock, "Lock Reminder in Place", Variant.Primary, tooltip: "Click to lock the reminder at its current position."))
            _scheduledOverlay.ExitMoveMode();

        const string resetLabel = "Reset Reminder Position";
        UiWrap.BeforeButton(FontAwesomeIcon.Undo, resetLabel);
        if (UiButton.Draw("reset", FontAwesomeIcon.Undo, resetLabel, Variant.Secondary, tooltip: "Snaps the reminder back to the top right of your screen."))
            _scheduledOverlay.ResetPosition();
    }

    private void DrawNearbyGamesSettings()
    {
        using var card = UiCard.Begin("nearby", CardStyle.Panel, "Nearby Games");
        if (!card.Success)
            return;

        var enabled = _config.NearbyGamesEnabled;
        const string enabledTooltip = "Checks every 30 seconds for games such as Spin the Bottle being played where you are standing. Your location is scrambled on your PC, and is only sent when there is a game there.";
        if (UiCheckbox.Draw("enabled", "Look for games near me", ref enabled, enabledTooltip))
        {
            _config.NearbyGamesEnabled = enabled;
            _config.Save();
        }

        using var disabled = ImRaii.Disabled(!_config.NearbyGamesEnabled);
        DrawNearbyWindowSetting();
        DrawPropsSetting();
        DrawPropSoundSettings();
    }

    private void DrawNearbyWindowSetting()
    {
        var opensItself = _config.NearbyWindowOpensItself;
        const string tooltip = "Opens once when you arrive, and again if another game starts. You can always open it with /gwnearby.";
        if (!UiCheckbox.Draw("window", "Open the Nearby Games window by itself", ref opensItself, tooltip))
            return;

        _config.NearbyWindowOpensItself = opensItself;
        _config.Save();
    }

    private void DrawPropsSetting()
    {
        var showsProps = _config.PropsEnabled;
        const string tooltip = "Shows things like the bottle on the floor or the ball machine. Only you and other players with Gamba Where can see them.";
        if (!UiCheckbox.Draw("props", "Show the props of nearby games", ref showsProps, tooltip))
            return;

        _config.PropsEnabled = showsProps;
        _config.Save();
    }

    private void DrawPropSoundSettings()
    {
        using var hidden = ImRaii.Disabled(!_config.PropsEnabled);

        var playsSounds = _config.PropSoundEnabled;
        const string soundTooltip = "Plays sounds such as the bottle spinning or the balls tumbling. They come from the prop and fade out as you walk away. Only changes what you hear.";
        if (UiCheckbox.Draw("propSounds", "Play the sounds of props", ref playsSounds, soundTooltip))
        {
            _config.PropSoundEnabled = playsSounds;
            _config.Save();
        }

        using var silent = ImRaii.Disabled(!_config.PropSoundEnabled);
        var volume = _config.PropSoundVolume;
        const string volumeTooltip = "How loud props are for you. They also follow the master and sound effects volume of the game.";
        if (!UiNumberField.Draw("propVolume", "Sound volume · %", ref volume, 0, 100, volumeTooltip))
            return;

        _config.PropSoundVolume = volume;
        _config.Save();
    }

    private void DrawMinimapHostSettings()
    {
        using var card = UiCard.Begin("minimap", CardStyle.Panel, "Minimap Host Icons");
        if (!card.Success)
            return;

        var enabled = _config.MinimapHostIconsEnabled;
        const string tooltip =
            "Places a game-coloured dice marker on your minimap for any active host who is in your current area/instance. " +
            "Hover the marker to see who they are. Uses the existing 30-second event refresh, so it adds no extra network traffic.";
        if (UiCheckbox.Draw("enabled", "Show a dice icon on the minimap for nearby hosts", ref enabled, tooltip))
        {
            _config.MinimapHostIconsEnabled = enabled;
            _config.Save();
        }

        UiText.Draw("Show markers for these games:", Tone.Muted);
        DrawMinimapGames();
    }

    private void DrawMinimapGames()
    {
        _minimapGames.Clear();
        foreach (var game in GambaEventsTab.KnownGameTypes)
        {
            if (_config.IsMinimapGameTypeEnabled(game))
                _minimapGames.Add(game);
        }

        var width = ImGui.GetContentRegionAvail().X;
        if (!GamePill.DrawSelector(GambaEventsTab.KnownGameTypes, _minimapGames, width, "minimap", _config.MinimapHostIconsEnabled))
            return;

        foreach (var game in GambaEventsTab.KnownGameTypes)
            _config.MinimapHostGameTypeEnabled[game] = _minimapGames.Contains(game);

        _config.Save();
    }

    private void DrawThemeColours()
    {
        var result = UiThemeEditor.Draw("theme");
        if (result == ThemeEditorResult.None)
            return;

        _config.ThemeOverrides = Palette.ExportChanges();
        _config.Save();
    }
}
