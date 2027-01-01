using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using ECommons;
using GambaWhere.Actions;
using GambaWhere.Alerting;
using GambaWhere.API;
using GambaWhere.Config;
using GambaWhere.Discord;
using GambaWhere.Events;
using GambaWhere.IPC;
using GambaWhere.Partyfinder;
using GambaWhere.Services;
using GambaWhere.State;
using GambaWhere.UI;
using GambaWhere.UI.Components;
using GambaWhere.UI.Tabs;
using PluginUI;
using PropKit.Places;
using PropKit.Props;
using PropKit.Sound;
using PropKit.Table;

namespace GambaWhere;

public sealed class GambaWhere : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IToastGui Toasts { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IPartyFinderGui PartyFinderGui { get; private set; } = null!;
    [PluginService] internal static IContextMenu ContextMenu { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;

    private const string MainCommand = "/gambawhere";
    private const string AliasCommand = "/gw";
    private const string ConfigCommand = "/gambawhereconfig";
    private const string NearbyCommand = "/gwnearby";

    private readonly WindowSystem _windowSystem = new("GambaWhere");
    private readonly MainWindow _mainWindow;
    private readonly SessionPillOverlay _pillOverlay;
    private readonly ScheduledSessionOverlay _scheduledOverlay;
    private readonly GambaEventsTab _eventsTab;
    private readonly UpcomingGambaEventsTab _upcomingTab;
    private readonly FindAVenueTab _findAVenueTab;
    private readonly FindAHostTab _findAHostTab;
    private readonly HostSessions _sessions;

    private readonly GambaWhereClient _client;
    private readonly GameStoreService _gameStoreService;
    private readonly CategoryService _categoryService;
    private readonly PlayerInfoService _playerInfo;
    private readonly SessionService _sessionService;
    private readonly SessionRulesEditor _rulesEditor;
    private readonly ScheduledSessionService _scheduledSessions;
    private readonly WebhookService _discordWebhook;
    private readonly ImageService _imageService;
    private readonly PartnerIpcManager _partnerIpcManager;
    private readonly AlertingService _alertingService;
    private readonly EventAlertFeedService _alertFeed;
    private readonly HostMarkerService _hostMarkerService;
    private readonly MinimapHostOverlay _minimapHostOverlay;
    private readonly PartyFinderLocator _partyFinderLocator;
    private readonly PlayerAlertContextMenu _playerAlertContextMenu;

    private readonly PropTableClient _propTableClient;
    private readonly SpinTheBottleClient _bottleClient;
    private readonly LotteryClient _lotteryClient;
    private readonly LotteryAccount _lotteryAccount;
    private readonly NearbyGamesService _nearbyGames;
    private readonly PropSounds _propSounds;
    private readonly CustomModels _customModels;
    private readonly PropDisplayService _propDisplay;
    private readonly JoinedGamesService _joinedGames;
    private readonly RosterLineListener _rosterLineListener;
    private readonly NearbyGamesWindow _nearbyWindow;

    public GambaWhere()
    {
        ECommonsMain.Init(PluginInterface, this);

        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Configuration.EnsureDefaultPresets();
        UiKit.Initialise(PluginInterface.UiBuilder, Configuration.ThemeOverrides);

        _client = new GambaWhereClient(Log);
        _imageService = new ImageService(PluginInterface, TextureProvider, Log);
        _categoryService = new CategoryService(_client, Configuration, Framework, Log);
        _gameStoreService = new GameStoreService(_client, Configuration, Framework, Log);

        _playerInfo = new PlayerInfoService(ClientState, ObjectTable, DataManager);
        _sessions = new HostSessions();
        var hostFormState = new HostFormState();

        var pluginDirectory =
            PluginInterface.AssemblyLocation.DirectoryName ?? PluginInterface.AssemblyLocation.FullName;

        _discordWebhook = new WebhookService(Log, Configuration, _sessions, pluginDirectory, _imageService);

        _sessionService = new SessionService(_client, _playerInfo, _sessions, Configuration, ClientState, Framework,
            Log,
            _discordWebhook, ChatGui);
        _rulesEditor = new SessionRulesEditor(_sessionService, _sessions);

        var eventTeleport = new LifestreamService(PluginInterface, _playerInfo, ChatGui, Log);
        var pfInterop = new LookingForGroupInterop(Log);
        _partyFinderLocator = new PartyFinderLocator(PartyFinderGui, Framework, ChatGui, Log, pfInterop, Condition);
        _eventsTab = new GambaEventsTab(_client, _imageService, eventTeleport, _playerInfo, _partyFinderLocator, Log);

        _scheduledSessions = new ScheduledSessionService(_client, _sessionService, _playerInfo, _imageService, Configuration, Framework, Log);
        _upcomingTab = new UpcomingGambaEventsTab(_client, _imageService, _scheduledSessions, _playerInfo);

        _propTableClient = new PropTableClient(Configuration.PropServerAddress, Log);
        _bottleClient = new SpinTheBottleClient(Configuration.SpinTheBottleServerAddress, Log);
        _lotteryClient = new LotteryClient(Configuration.LotteryServerAddress, Log);
        _lotteryAccount = new LotteryAccount(_lotteryClient, Configuration);
        var places = new PlaceTracker(ObjectTable, ClientState, Condition);
        _nearbyGames = new NearbyGamesService(_propTableClient, places, _playerInfo, Configuration);
        _propSounds = new PropSounds(ObjectTable, GameGui, GameConfig, Log);
        _customModels = new CustomModels(PluginInterface, Log);
        _propDisplay = new PropDisplayService(_nearbyGames, places, _playerInfo, _propSounds, _customModels, Configuration, DataManager, Log);
        _joinedGames = new JoinedGamesService(
            _bottleClient, _lotteryClient, _lotteryAccount, _nearbyGames, _propDisplay, _playerInfo, new ChatSender(ChatGui, Log), ChatGui);
        _rosterLineListener = new RosterLineListener(ChatGui, _joinedGames);

        var nearbyList = new NearbyGamesList(_nearbyGames, _joinedGames, _playerInfo, Configuration);
        var nearbyTab = new NearbyGamesTab(nearbyList);
        var bottlePanel = new SpinTheBottlePanel(new PlayerTargeter(TargetManager, _playerInfo, ChatGui), _propDisplay, _customModels);
        var lotteryPanel = new LotteryPanel(_lotteryAccount, _propDisplay, _customModels, Configuration);
        _nearbyWindow = new NearbyGamesWindow(_nearbyGames, _joinedGames, nearbyList, bottlePanel, lotteryPanel, Configuration);

        var hostTab = new HostGambaTab(_sessionService, _playerInfo, _client, _sessions, Configuration, hostFormState, _imageService, _categoryService, _scheduledSessions, _rulesEditor);
        var gameListTab = new GameListTab(_imageService, _gameStoreService);
        var profilesTab = new ProfilesTab(Configuration, _imageService, _playerInfo);
        _findAVenueTab = new FindAVenueTab(_client, _imageService, Configuration, _gameStoreService, _playerInfo, ChatGui, Log);
        _findAHostTab = new FindAHostTab(_client, _imageService, Configuration, _gameStoreService, _playerInfo, ChatGui, Log);

        _pillOverlay = new SessionPillOverlay(_sessions, Configuration, _sessionService, _rulesEditor);
        _scheduledOverlay = new ScheduledSessionOverlay(_scheduledSessions, Configuration);

        var settingsTab = new SettingsTab(Configuration, _imageService, Log, _pillOverlay, _scheduledOverlay);
        var supportTab = new SupportTab(_imageService);
        var discordBotTab = new DiscordBotTab(_imageService);
        var addVenueTab = new AddVenueTab(_imageService);
        var discordTab = new DiscordWebhookTab(Configuration, _discordWebhook, _imageService, Log);
        var alertsTab = new AlertsTab(Configuration, _client, DataManager);
        var guideTab = new GuideTab();

        _mainWindow =
            new MainWindow(_eventsTab, _upcomingTab, nearbyTab, hostTab, profilesTab, gameListTab, _findAVenueTab, _findAHostTab, settingsTab, supportTab, discordBotTab, addVenueTab, discordTab, alertsTab, guideTab, _imageService);
        _windowSystem.AddWindow(_mainWindow);
        _windowSystem.AddWindow(_pillOverlay);
        _windowSystem.AddWindow(_scheduledOverlay);
        _windowSystem.AddWindow(_nearbyWindow);

        _alertingService = new AlertingService(
            Configuration,
            _sessions,
            ChatGui,
            Toasts,
            Framework,
            Log,
            _mainWindow.OpenEventsTabExpanded);

        _playerAlertContextMenu = new PlayerAlertContextMenu(ContextMenu, Configuration, ChatGui, _playerInfo);

        _hostMarkerService = new HostMarkerService(ObjectTable, _playerInfo, Configuration);
        _minimapHostOverlay = new MinimapHostOverlay(_hostMarkerService, GameGui, ClientState, _playerInfo, DataManager);
        _windowSystem.AddWindow(_minimapHostOverlay);

        _alertFeed = new EventAlertFeedService(_client, Log, Condition, Configuration)
        {
            OnEventsRefreshed = events =>
            {
                _alertingService.OnEventsRefreshed(events);
                _hostMarkerService.OnEventsRefreshed(events);
            }
        };

        _partnerIpcManager = new PartnerIpcManager(
            PluginInterface, _mainWindow, hostTab, ChatGui, Framework, Configuration, Log);

        hostTab.GetHostAutomaticRuleSources = () => _partnerIpcManager.GetRuleSources(hostTab.GetSelectedGameType());

        _sessionService.RefreshAutomaticRulesFromIpc = _partnerIpcManager.GetRules;
        _scheduledSessions.ResolveAutomaticRules = _partnerIpcManager.GetRules;

        CommandManager.AddHandler(MainCommand, new CommandInfo(OnCommand)
        {
            HelpMessage = "Opens the Gamba Where window."
        });
        CommandManager.AddHandler(AliasCommand, new CommandInfo(OnCommand)
        {
            HelpMessage = "Alias for /gambawhere."
        });
        CommandManager.AddHandler(ConfigCommand, new CommandInfo(OnConfigCommand)
        {
            HelpMessage = "Opens the Gamba Where settings tab."
        });
        CommandManager.AddHandler(NearbyCommand, new CommandInfo(OnNearbyCommand)
        {
            HelpMessage = "Opens the Nearby Games window, where you join and play games in the place where you are."
        });

        PluginInterface.UiBuilder.Draw += _windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += OpenConfigUi;
        Framework.Update += OnFrameworkUpdate;

        Log.Information("GambaWhere loaded.");
    }

    internal Configuration Configuration { get; }

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (_mainWindow.IsEventsTabSelected)
            _eventsTab.Tick();
        if (_mainWindow.IsUpcomingTabSelected)
            _upcomingTab.Tick();
        _nearbyGames.Tick();
        _lotteryAccount.Tick();
        _joinedGames.Tick();
        _propDisplay.Tick((float)framework.UpdateDelta.TotalSeconds);
        _alertFeed.Tick();
        _hostMarkerService.Tick();
        _scheduledSessions.Tick();
        _pillOverlay.IsOpen = (_sessions.AnyActive || _pillOverlay.IsMoving) && Configuration.PillOverlayEnabled;
        _scheduledOverlay.IsOpen =
            (_scheduledSessions.HasDue || _scheduledOverlay.IsMoving) && Configuration.ScheduledOverlayEnabled;
        _minimapHostOverlay.IsOpen =
            Configuration.MinimapHostIconsEnabled && _playerInfo.IsLoggedIn && _hostMarkerService.Markers.Count > 0;
    }

    private void OnCommand(string command, string args) => _mainWindow.Toggle();

    private void OnConfigCommand(string command, string args) => OpenConfigUi();

    private void OnNearbyCommand(string command, string args) => _nearbyWindow.Toggle();

    private void ToggleMainUi() => _mainWindow.Toggle();

    private void OpenConfigUi() => _mainWindow.OpenSettingsTab();

    public void Dispose()
    {
        Framework.Update -= OnFrameworkUpdate;
        _propDisplay.Dispose();
        _customModels.Dispose();
        _propSounds.Dispose();
        _eventsTab.Dispose();
        _upcomingTab.Dispose();
        _findAVenueTab.Dispose();
        _findAHostTab.Dispose();
        _alertFeed.Dispose();
        _alertingService.Dispose();
        _playerAlertContextMenu.Dispose();
        PluginInterface.UiBuilder.Draw -= _windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenConfigUi;

        _windowSystem.RemoveAllWindows();
        _nearbyWindow.Dispose();
        _rosterLineListener.Dispose();
        _joinedGames.Dispose();
        _nearbyGames.Dispose();
        _lotteryClient.Dispose();
        _bottleClient.Dispose();
        _propTableClient.Dispose();
        _mainWindow.Dispose();
        _pillOverlay.Dispose();
        _scheduledOverlay.Dispose();
        _minimapHostOverlay.Dispose();
        _hostMarkerService.Dispose();
        _partyFinderLocator.Dispose();

        _partnerIpcManager.Dispose();

        CommandManager.RemoveHandler(MainCommand);
        CommandManager.RemoveHandler(AliasCommand);
        CommandManager.RemoveHandler(ConfigCommand);
        CommandManager.RemoveHandler(NearbyCommand);

        _scheduledSessions.Dispose();
        _rulesEditor.Dispose();
        _sessionService.Dispose();
        _discordWebhook.Dispose();
        _gameStoreService.Dispose();
        _categoryService.Dispose();
        _client.Dispose();
        _imageService.Dispose();
        UiKit.Dispose();

        ECommonsMain.Dispose();
    }
}
