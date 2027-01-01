using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using GambaWhere.State;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public sealed class GuideTab
{
    private static readonly string[] HostSteps =
    [
        "Make a profile under Host, Profiles if you want players to see your picture, bio and favourite games.",
        "Open Host Gamba and choose your profile, your venue and the game you are running.",
        "Fill in the rules or load a preset. If you run the game with a supported plugin, Rules Source can read them for you.",
        "Add a short description. Turn on Auto End Session if you want the session to close by itself.",
        "Stand where you are hosting and press Start Session. Your location comes from your character and is updated while you host.",
        "Press Take a Break to pause and Stop Session when you are done. The session pill on your screen can do both too, and its pencil button edits your manual rules.",
    ];

    private static readonly string[] FindSteps =
    [
        "Open Events, Live for games running now, or Events, Upcoming for what is planned.",
        "Narrow the list by game type and data centre.",
        "Press Game Info for the rules, location and Discord link. Click a host's name to see their profile.",
        "Press Teleport to travel there. This needs the Lifestream plugin.",
        "Use Find in PF to open the host's Party Finder listing. It works when the event is on your current data centre.",
        "Add an alert under Events, Alerts to be told when a game, host or venue you like goes live.",
    ];

    private static readonly string[] NearbySteps =
    [
        "Go to a place where somebody is hosting a game with props, such as Spin the Bottle or the Eorzea Lottery. The Nearby Games window opens by itself.",
        "Press Join. If the game needs a code, ask the host for it and type it in first.",
        "For the Eorzea Lottery, press Open the Lottery to watch the balls being drawn. Sign in there with your OOF passcode to buy tickets and see yours.",
        "Play from the game's tab. When it is your turn, its button posts your roll in chat for you.",
        "Go back to the Nearby tab to join another game. You can be in several at once.",
        "Press Leave Game when you are done. If you walk away or close the window, you keep your place.",
        "Choose whether the window opens by itself, and whether you see and hear the props, under Settings, UI. The OOF Brew bottle and the ball machine need Penumbra. Without it you see the Elixir or a table instead.",
    ];

    private static readonly string[] MapSteps =
    [
        "The dice are on from the start. Turn them off, or choose which games to show, under Settings, UI.",
        "Go to the area the host is in. The dice appear once your game has loaded that player.",
        "Follow the coloured dice on your minimap. Dice on the edge point towards a host who is further away.",
        "Hover over the dice to see the host, the game and its rules.",
    ];

    private static readonly string[] VenueSteps =
    [
        "Join the OOF Games Discord and open #add_venue, under the Support category.",
        "Press Add New Venue on the guide post there.",
        "Enter a Partake URL, or type the venue name, Discord URL and image yourself.",
        "An OOF Games mod approves it on Discord. This is almost instant when a mod is available.",
        "Once it is approved, pick it from the Venue list on Host Gamba.",
    ];

    private static readonly string[] RecruitmentSteps =
    [
        "Venues: open Find a Host to see who is available, or press Create Venue Post on Find a Venue.",
        "Hosts: open Find a Venue to see who is recruiting, or press Create Host Post on Find a Host.",
        "Press Details for the games, opening hours and whether a bank is offered or wanted.",
        "Press Contact to copy a /tell to the person who posted.",
    ];

    public event Action? HostRequested;

    public event Action? EventsRequested;

    public event Action? NearbyRequested;

    public event Action? MapSettingsRequested;

    public event Action? AddVenueRequested;

    public event Action? RecruitmentRequested;

    public void Draw()
    {
        DrawHosting();

        using (var columns = UiColumns.Begin("finding", [1f, 1f]))
        {
            DrawFinding();
            columns.Next();
            DrawMap();
        }

        DrawNearby();

        using (var columns = UiColumns.Begin("venues", [1f, 1f]))
        {
            DrawAddVenue();
            columns.Next();
            DrawRecruitment();
        }

        DrawCommands();
    }

    private void DrawHosting()
    {
        using var card = UiCard.Begin("host", CardStyle.Feature, "How to Host", "From setting up to closing the table.");
        if (!card.Success)
            return;

        if (card.HeaderAction("open", FontAwesomeIcon.ArrowRight, "Go to Host Gamba", Variant.Accent))
            HostRequested?.Invoke();

        UiDivider.Draw();
        DrawStepsInColumns(HostSteps);
        UiNotice.Draw(
            "Not ready yet? Schedule Session puts it on Upcoming Gamba Events, once or on repeat, and reminds you when it is due. "
                + $"You can host up to {HostSessions.MaxConcurrent} sessions at once.");
    }

    private void DrawFinding()
    {
        using var card = UiCard.Begin("find", CardStyle.Feature, "How to Find a Host", "Using the plugin.", stretch: true);
        if (!card.Success)
            return;

        UiDivider.Draw();
        DrawSteps(FindSteps);

        using var footer = card.BeginFooter();
        if (UiButton.Draw("open", FontAwesomeIcon.ArrowRight, "Go to Live Events", Variant.Accent))
            EventsRequested?.Invoke();
    }

    private void DrawNearby()
    {
        using var card = UiCard.Begin("nearby", CardStyle.Feature, "Play a Game Nearby", "For games you can see in the world around you.");
        if (!card.Success)
            return;

        if (card.HeaderAction("open", FontAwesomeIcon.ArrowRight, "Go to Nearby Games", Variant.Accent))
            NearbyRequested?.Invoke();

        UiDivider.Draw();
        DrawStepsInColumns(NearbySteps);
    }

    private void DrawMap()
    {
        using var card = UiCard.Begin("map", CardStyle.Feature, "Find a Host on the Minimap", "Look for the dice when you are nearby.", stretch: true);
        if (!card.Success)
            return;

        UiDivider.Draw();
        DrawSteps(MapSteps);
        UiText.Draw("Each game has its own colour:", Tone.Muted);
        GamePill.DrawList(GambaEventsTab.KnownGameTypes, ImGui.GetContentRegionAvail().X);

        using var footer = card.BeginFooter();
        if (UiButton.Draw("open", FontAwesomeIcon.ArrowRight, "Go to Minimap Settings", Variant.Accent))
            MapSettingsRequested?.Invoke();
    }

    private void DrawAddVenue()
    {
        using var card = UiCard.Begin("addVenue", CardStyle.Feature, "How to Add a Venue", "So hosts can pick it from the list.", stretch: true);
        if (!card.Success)
            return;

        UiDivider.Draw();
        DrawSteps(VenueSteps);

        using var footer = card.BeginFooter();
        if (UiButton.Draw("open", FontAwesomeIcon.ArrowRight, "Go to Add Venue", Variant.Accent))
            AddVenueRequested?.Invoke();
    }

    private void DrawRecruitment()
    {
        using var card = UiCard.Begin("recruitment", CardStyle.Feature, "Hire a Host or Join a Venue", "Using the Recruitment board.", stretch: true);
        if (!card.Success)
            return;

        UiDivider.Draw();
        DrawSteps(RecruitmentSteps);

        using var footer = card.BeginFooter();
        if (UiButton.Draw("open", FontAwesomeIcon.ArrowRight, "Go to Recruitment", Variant.Accent))
            RecruitmentRequested?.Invoke();
    }

    private static void DrawStepsInColumns(ReadOnlySpan<string> steps)
    {
        var firstColumnCount = (steps.Length + 1) / 2;

        using var columns = UiColumns.Begin("steps", [1f, 1f]);
        for (var index = 0; index < steps.Length; index++)
        {
            if (index == firstColumnCount)
                columns.Next();

            UiNumberedStep.Draw(index + 1, steps[index]);
        }
    }

    private static void DrawSteps(ReadOnlySpan<string> steps)
    {
        for (var index = 0; index < steps.Length; index++)
            UiNumberedStep.Draw(index + 1, steps[index]);
    }

    private static void DrawCommands()
    {
        using var card = UiCard.Begin("commands", CardStyle.Feature, "Commands", "Quick shortcuts from chat.");
        if (!card.Success)
            return;

        UiDivider.Draw();
        UiKeyRow.Draw("/gambawhere", "Opens or closes this window");
        UiKeyRow.Draw("/gw", "Opens or closes this window");
        UiKeyRow.Draw("/gambawhereconfig", "Opens this window on the settings section");
        UiKeyRow.Draw("/gwnearby", "Opens or closes the Nearby Games window");
    }
}
