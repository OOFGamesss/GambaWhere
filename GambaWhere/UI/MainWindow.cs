using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using GambaWhere.Services;
using GambaWhere.UI.Tabs;
using PluginUI.Layout;

namespace GambaWhere.UI;

public class MainWindow : UiWindow, IDisposable
{
    private const string PluginName = "Gamba Where";
    private const string StudioName = "OOF GAMES";
    private const string PluginImage = "Icons/gambawhere-small.png";
    private const string StudioImage = "Icons/oofgames-small.png";

    private readonly GambaEventsTab _eventsTab;
    private readonly UpcomingGambaEventsTab _upcomingTab;
    private readonly NearbyGamesTab _nearbyTab;
    private readonly HostGambaTab _hostTab;
    private readonly ProfilesTab _profilesTab;
    private readonly GameListTab _gameListTab;
    private readonly FindAVenueTab _findAVenueTab;
    private readonly FindAHostTab _findAHostTab;
    private readonly DiscordBotTab _discordBotTab;
    private readonly AddVenueTab _addVenueTab;
    private readonly DiscordWebhookTab _discordWebhookTab;
    private readonly SettingsTab _settingsTab;
    private readonly SupportTab _supportTab;
    private readonly AlertsTab _alertsTab;
    private readonly GuideTab _guideTab;
    private readonly ImageService _images;

    private Tab _selected = Tab.Events;
    private bool _eventsExpanded;
    private bool _hostExpanded;
    private bool _recruitmentExpanded;
    private bool _guideExpanded;
    private bool _settingsExpanded;

    public MainWindow(
        GambaEventsTab eventsTab,
        UpcomingGambaEventsTab upcomingTab,
        NearbyGamesTab nearbyTab,
        HostGambaTab hostTab,
        ProfilesTab profilesTab,
        GameListTab gameListTab,
        FindAVenueTab findAVenueTab,
        FindAHostTab findAHostTab,
        SettingsTab settingsTab,
        SupportTab supportTab,
        DiscordBotTab discordBotTab,
        AddVenueTab addVenueTab,
        DiscordWebhookTab discordWebhookTab,
        AlertsTab alertsTab,
        GuideTab guideTab,
        ImageService images)
        : base("Gamba Where##MainWindow")
    {
        Size = new Vector2(1180f, 900f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(640f, 400f),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };

        _eventsTab = eventsTab;
        _upcomingTab = upcomingTab;
        _nearbyTab = nearbyTab;
        _hostTab = hostTab;
        _profilesTab = profilesTab;
        _gameListTab = gameListTab;
        _findAVenueTab = findAVenueTab;
        _findAHostTab = findAHostTab;
        _settingsTab = settingsTab;
        _supportTab = supportTab;
        _discordBotTab = discordBotTab;
        _addVenueTab = addVenueTab;
        _discordWebhookTab = discordWebhookTab;
        _alertsTab = alertsTab;
        _guideTab = guideTab;
        _images = images;

        _guideTab.HostRequested += ShowHost;
        _guideTab.EventsRequested += ShowEvents;
        _guideTab.NearbyRequested += ShowNearby;
        _guideTab.MapSettingsRequested += OpenSettingsTab;
        _guideTab.AddVenueRequested += ShowAddVenue;
        _guideTab.RecruitmentRequested += ShowRecruitment;
    }

    public bool IsEventsTabSelected => IsOpen && _selected == Tab.Events;

    public bool IsUpcomingTabSelected => IsOpen && _selected == Tab.Upcoming;

    public void OpenSettingsTab()
    {
        IsOpen = true;
        SelectTab(Tab.SettingsUi);
    }

    public void OpenHostGambaTab()
    {
        IsOpen = true;
        SelectTab(Tab.Host);
    }

    public void OpenEventsTabExpanded(string characterName)
    {
        IsOpen = true;
        ShowTab(Tab.Events);
        _eventsTab.EnsureLoaded();
        _eventsTab.ExpandAndScrollTo(characterName);
    }

    protected override void DrawContents()
    {
        var pluginImage = _images.GetBundledTexture(PluginImage);
        var studioImage = _images.GetBundledTexture(StudioImage);

        using (var sidebar = UiSidebar.Begin("sidebar", pluginImage, PluginName, StudioName, studioImage))
        {
            if (sidebar.Success)
                DrawSidebar(sidebar);
        }

        DrawSelectedTab();
    }

    private void ShowHost() => SelectTab(Tab.Host);

    private void ShowEvents() => SelectTab(Tab.Events);

    private void ShowNearby() => SelectTab(Tab.Nearby);

    private void ShowRecruitment() => SelectTab(Tab.FindVenue);

    private void ShowAddVenue() => SelectTab(Tab.AddVenue);

    private void DrawSidebar(in UiSidebar.Scope sidebar)
    {
        using (var rows = sidebar.BeginRows())
        {
            if (rows.Success)
                DrawNavigation();
        }

        using var footer = sidebar.BeginFooter();
        if (footer.Success)
            DrawNavItem(Tab.Support, FontAwesomeIcon.QuestionCircle, "Support");
    }

    private void DrawNavigation()
    {
        DrawEventsNav();
        DrawHostNav();
        DrawRecruitmentNav();
        DrawNavItem(Tab.GameList, FontAwesomeIcon.Store, "Game Store");
        DrawGuideNav();
        DrawSettingsNav();
    }

    private void DrawEventsNav()
    {
        var isSelected = IsEventsGroup(_selected);
        if (UiSidebar.Group("tab_Events", FontAwesomeIcon.Dice, "Events", isSelected, _eventsExpanded))
            ToggleGroup(ref _eventsExpanded, Tab.Events);

        if (!_eventsExpanded)
            return;

        DrawSubItem(Tab.Events, FontAwesomeIcon.BroadcastTower, "Live");
        DrawSubItem(Tab.Upcoming, FontAwesomeIcon.CalendarAlt, "Upcoming");
        DrawSubItem(Tab.Nearby, FontAwesomeIcon.MapMarkerAlt, "Nearby");
        DrawSubItem(Tab.Alerts, FontAwesomeIcon.Bell, "Alerts");
    }

    private void DrawHostNav()
    {
        var isSelected = IsHostGroup(_selected);
        if (UiSidebar.Group("tab_Host", FontAwesomeIcon.HandHoldingUsd, "Host", isSelected, _hostExpanded))
            ToggleGroup(ref _hostExpanded, Tab.Host);

        if (!_hostExpanded)
            return;

        DrawSubItem(Tab.Host, FontAwesomeIcon.PlayCircle, "Host Gamba");
        DrawSubItem(Tab.Profiles, FontAwesomeIcon.IdBadge, "Profiles");
    }

    private void DrawRecruitmentNav()
    {
        var isSelected = IsRecruitmentGroup(_selected);
        if (UiSidebar.Group("tab_Recruitment", FontAwesomeIcon.Handshake, "Recruitment", isSelected, _recruitmentExpanded))
            ToggleGroup(ref _recruitmentExpanded, Tab.FindVenue);

        if (!_recruitmentExpanded)
            return;

        DrawSubItem(Tab.FindVenue, FontAwesomeIcon.Store, "Find a Venue");
        DrawSubItem(Tab.FindHost, FontAwesomeIcon.UserTie, "Find a Host");
    }

    private void DrawGuideNav()
    {
        var isSelected = IsGuideGroup(_selected);
        if (UiSidebar.Group("tab_Guide", FontAwesomeIcon.BookOpen, "Guide", isSelected, _guideExpanded))
            ToggleGroup(ref _guideExpanded, Tab.Guide);

        if (!_guideExpanded)
            return;

        DrawSubItem(Tab.Guide, FontAwesomeIcon.ListOl, "Getting Started");
        DrawSubItem(Tab.AddVenue, FontAwesomeIcon.Plus, "Add Venue");
        DrawSubItem(Tab.DiscordBot, FontAwesomeIcon.Robot, "Gamba Where Bot");
    }

    private void DrawSettingsNav()
    {
        var isSelected = IsSettingsGroup(_selected);
        if (UiSidebar.Group("tab_Settings", FontAwesomeIcon.Cog, "Settings", isSelected, _settingsExpanded))
            ToggleGroup(ref _settingsExpanded, Tab.SettingsUi);

        if (!_settingsExpanded)
            return;

        DrawSubItem(Tab.SettingsUi, FontAwesomeIcon.Palette, "UI");
        DrawSubItem(Tab.SettingsChat, FontAwesomeIcon.CommentDots, "Chat");
        DrawSubItem(Tab.SettingsWebhook, FontAwesomeIcon.Comments, "Discord Webhook");
        DrawSubItem(Tab.SettingsBooster, FontAwesomeIcon.Gem, "Booster Key");
        DrawSubItem(Tab.SettingsOther, FontAwesomeIcon.EllipsisH, "Other");
    }

    private void DrawNavItem(Tab tab, FontAwesomeIcon icon, string label)
    {
        if (UiSidebar.Row($"tab_{tab}", icon, label, _selected == tab))
            SelectTab(tab);
    }

    private void DrawSubItem(Tab tab, FontAwesomeIcon icon, string label)
    {
        if (UiSidebar.SubRow($"tab_{tab}", icon, label, _selected == tab))
            SelectTab(tab);
    }

    private void ToggleGroup(ref bool isExpanded, Tab firstTab)
    {
        if (isExpanded)
        {
            isExpanded = false;
            return;
        }

        SelectTab(firstTab);
    }

    private void SelectTab(Tab tab)
    {
        ShowTab(tab);
        NotifySelected(tab);
    }

    private void ShowTab(Tab tab)
    {
        _selected = tab;
        _eventsExpanded = IsEventsGroup(tab);
        _hostExpanded = IsHostGroup(tab);
        _recruitmentExpanded = IsRecruitmentGroup(tab);
        _guideExpanded = IsGuideGroup(tab);
        _settingsExpanded = IsSettingsGroup(tab);
    }

    private void NotifySelected(Tab tab)
    {
        switch (tab)
        {
            case Tab.Events:
                _eventsTab.RequestRefresh();
                break;
            case Tab.Upcoming:
                _upcomingTab.RequestRefresh();
                break;
            case Tab.Host:
                _hostTab.OnSelected();
                break;
            case Tab.FindVenue:
                _findAVenueTab.OnSelected();
                break;
            case Tab.FindHost:
                _findAHostTab.OnSelected();
                break;
            case Tab.GameList:
                _gameListTab.OnSelected();
                break;
        }
    }

    private void DrawSelectedTab()
    {
        switch (_selected)
        {
            case Tab.Events:
                _eventsTab.EnsureLoaded();
                DrawPage("events", "Live Gamba Events", "Games that are running right now.", _eventsTab.Draw);
                break;
            case Tab.Upcoming:
                _upcomingTab.EnsureLoaded();
                DrawPage("upcoming", "Upcoming Gamba Events", "Sessions that hosts have scheduled.", _upcomingTab.Draw);
                break;
            case Tab.Nearby:
                DrawPage("nearby", "Nearby Games", "Games you can join in the place where you are standing.", _nearbyTab.Draw);
                break;
            case Tab.Host:
                DrawPage("host", "Host Gamba", "Put your own session on the list.", _hostTab.Draw);
                break;
            case Tab.Profiles:
                DrawPage("profiles", "Profiles", "How other players see you as a host.", _profilesTab.Draw);
                break;
            case Tab.GameList:
                DrawPage("store", "Game Store", "Plugins and tools for running your own games.", _gameListTab.Draw);
                break;
            case Tab.FindVenue:
                DrawSectionPage("Recruitment", "Find a Venue", _findAVenueTab.Draw);
                break;
            case Tab.FindHost:
                DrawSectionPage("Recruitment", "Find a Host", _findAHostTab.Draw);
                break;
            case Tab.Alerts:
                DrawPage("alerts", "Alerts", "Be told when a game you like goes live.", _alertsTab.Draw);
                break;
            case Tab.AddVenue:
                DrawPage("addVenue", "Add Venue", "Put your venue on Gamba Where.", _addVenueTab.Draw);
                break;
            case Tab.DiscordBot:
                DrawPage("discordBot", "Gamba Where Bot", "Show live games in your own Discord server.", _discordBotTab.Draw);
                break;
            case Tab.Guide:
                DrawPage("guide", "Getting Started", "How to host, add your venue and find a game.", _guideTab.Draw);
                break;
            case Tab.SettingsUi:
                DrawSectionPage("Settings", "UI", _settingsTab.DrawUiSection);
                break;
            case Tab.SettingsChat:
                DrawSectionPage("Settings", "Chat", _settingsTab.DrawChatSection);
                break;
            case Tab.SettingsWebhook:
                DrawSectionPage("Settings", "Discord Webhook", _discordWebhookTab.Draw);
                break;
            case Tab.SettingsBooster:
                DrawSectionPage("Settings", "Booster Key", _settingsTab.DrawBoosterSection);
                break;
            case Tab.SettingsOther:
                DrawSectionPage("Settings", "Other", _settingsTab.DrawOtherSection);
                break;
            case Tab.Support:
                DrawPage("support", "Support", $"{PluginName} / Support", _supportTab.Draw);
                break;
        }
    }

    private static bool IsEventsGroup(Tab tab) => tab is Tab.Events or Tab.Upcoming or Tab.Nearby or Tab.Alerts;

    private static bool IsHostGroup(Tab tab) => tab is Tab.Host or Tab.Profiles;

    private static bool IsRecruitmentGroup(Tab tab) => tab is Tab.FindVenue or Tab.FindHost;

    private static bool IsGuideGroup(Tab tab) => tab is Tab.Guide or Tab.AddVenue or Tab.DiscordBot;

    private static bool IsSettingsGroup(Tab tab) =>
        tab is Tab.SettingsUi or Tab.SettingsChat or Tab.SettingsWebhook or Tab.SettingsBooster or Tab.SettingsOther;

    private static void DrawSectionPage(string group, string name, Action drawContents)
    {
        var title = $"{group} / {name}";
        DrawPage(title, title, $"{PluginName} / {title}", drawContents);
    }

    private static void DrawPage(string id, string title, string subtitle, Action drawContents)
    {
        using var page = UiPage.Begin(id, title, subtitle);
        if (page.Success)
            drawContents();
    }

    private enum Tab
    {
        Events,
        Upcoming,
        Nearby,
        Alerts,
        Host,
        Profiles,
        FindVenue,
        FindHost,
        GameList,
        Guide,
        AddVenue,
        DiscordBot,
        SettingsUi,
        SettingsChat,
        SettingsWebhook,
        SettingsBooster,
        SettingsOther,
        Support,
    }

    public void Dispose()
    {
        _guideTab.RecruitmentRequested -= ShowRecruitment;
        _guideTab.AddVenueRequested -= ShowAddVenue;
        _guideTab.MapSettingsRequested -= OpenSettingsTab;
        _guideTab.NearbyRequested -= ShowNearby;
        _guideTab.EventsRequested -= ShowEvents;
        _guideTab.HostRequested -= ShowHost;
        _hostTab.Dispose();
    }
}
