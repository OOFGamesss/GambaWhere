using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using GambaWhere.Config;
using GambaWhere.Services;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Layout;

namespace GambaWhere.UI;

public sealed class NearbyGamesWindow : UiWindow, IDisposable
{
    private readonly NearbyGamesService _nearbyGames;
    private readonly JoinedGamesService _joinedGames;
    private readonly NearbyGamesList _list;
    private readonly SpinTheBottlePanel _bottlePanel;
    private readonly LotteryPanel _lotteryPanel;
    private readonly Configuration _config;

    private string _selectedGame = "";

    public NearbyGamesWindow(
        NearbyGamesService nearbyGames,
        JoinedGamesService joinedGames,
        NearbyGamesList list,
        SpinTheBottlePanel bottlePanel,
        LotteryPanel lotteryPanel,
        Configuration config)
        : base("Nearby Games##GambaWhereNearby", scale: WindowScale.Compact)
    {
        Size = new Vector2(384f, 624f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(288f, 256f),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };

        _nearbyGames = nearbyGames;
        _joinedGames = joinedGames;
        _list = list;
        _bottlePanel = bottlePanel;
        _lotteryPanel = lotteryPanel;
        _config = config;

        _nearbyGames.GameFound += OnGameFound;
        _joinedGames.Joined += ShowGame;
        _list.OpenRequested += ShowGame;
    }

    protected override void DrawContents()
    {
        var selected = FindSelected();
        if (selected == null)
            DrawListPage();
        else
            DrawGamePage(selected);
    }

    private void DrawListPage()
    {
        using var page = UiPage.Begin("list", "Nearby Games", "Games you can join right here.");
        if (!page.Success)
            return;

        DrawTabs();
        _list.Draw();
    }

    private void DrawGamePage(IPropGame game)
    {
        using var page = UiPage.Begin(game.SessionCheck, game.Title, $"Hosted by {game.HostName}");
        if (!page.Success)
            return;

        DrawTabs();
        if (game is SpinTheBottleGame bottleGame)
            _bottlePanel.Draw(bottleGame);
        else if (game is LotteryGame lotteryGame)
            _lotteryPanel.Draw(lotteryGame);
    }

    private void DrawTabs()
    {
        if (_joinedGames.Games.Count == 0)
            return;

        using var tabs = UiSegments.Begin("tabs", "");
        if (tabs.Option("Nearby", FindSelected() == null))
            _selectedGame = "";

        foreach (var game in _joinedGames.Games)
        {
            if (!game.HasStarted)
                continue;

            using var id = ImRaii.PushId(game.SessionCheck);
            if (tabs.Option(DescribeTab(game), game.SessionCheck == _selectedGame, tooltip: $"Hosted by {game.HostName}"))
                _selectedGame = game.SessionCheck;
        }
    }

    private string DescribeTab(IPropGame game)
    {
        var name = HasNamesake(game) ? $"{game.Title}, {game.HostName}" : game.Title;
        return game.IsYourTurn ? $"{name}: your turn" : name;
    }

    private bool HasNamesake(IPropGame game)
    {
        foreach (var other in _joinedGames.Games)
        {
            if (other != game && other.Title == game.Title)
                return true;
        }

        return false;
    }

    private IPropGame? FindSelected()
    {
        foreach (var game in _joinedGames.Games)
        {
            if (game.SessionCheck == _selectedGame)
                return game;
        }

        return null;
    }

    private void OnGameFound()
    {
        if (_config.NearbyWindowOpensItself)
            IsOpen = true;
    }

    private void ShowGame(IPropGame game)
    {
        _selectedGame = game.SessionCheck;
        IsOpen = true;
    }

    public void Dispose()
    {
        _list.OpenRequested -= ShowGame;
        _joinedGames.Joined -= ShowGame;
        _nearbyGames.GameFound -= OnGameFound;
    }
}
