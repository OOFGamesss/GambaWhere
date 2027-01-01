using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using GambaWhere.Actions;
using GambaWhere.API;
using GambaWhere.Games;
using GambaWhere.Models;
using PropKit.Table;

namespace GambaWhere.Services;

public sealed class JoinedGamesService : IDisposable
{
    private const string ChatSourceTag = "Gamba Where";

    private readonly SpinTheBottleClient _bottleClient;
    private readonly LotteryClient _lotteryClient;
    private readonly LotteryAccount _lotteryAccount;
    private readonly NearbyGamesService _nearbyGames;
    private readonly PropDisplayService _propDisplay;
    private readonly PlayerInfoService _playerInfo;
    private readonly ChatSender _chat;
    private readonly IChatGui _chatGui;

    private readonly List<IPropGame> _games = [];
    private readonly Dictionary<string, string> _problems = [];
    private string _playerName = "";

    public event Action<IPropGame>? Joined;

    public JoinedGamesService(
        SpinTheBottleClient bottleClient,
        LotteryClient lotteryClient,
        LotteryAccount lotteryAccount,
        NearbyGamesService nearbyGames,
        PropDisplayService propDisplay,
        PlayerInfoService playerInfo,
        ChatSender chat,
        IChatGui chatGui)
    {
        _bottleClient = bottleClient;
        _lotteryClient = lotteryClient;
        _lotteryAccount = lotteryAccount;
        _nearbyGames = nearbyGames;
        _propDisplay = propDisplay;
        _playerInfo = playerInfo;
        _chat = chat;
        _chatGui = chatGui;
    }

    public IReadOnlyList<IPropGame> Games => _games;

    public IPropGame? Find(NearbyListing listing)
    {
        foreach (var game in _games)
        {
            if (game.SessionCheck == listing.SessionCheck)
                return game;
        }

        return null;
    }

    public string ProblemWith(NearbyListing listing) => _problems.GetValueOrDefault(listing.SessionCheck, "");

    public void Join(NearbyListing listing, string password)
    {
        var playerName = _playerInfo.GetName();
        if (string.IsNullOrEmpty(playerName) || Find(listing) != null)
            return;

        _problems.Remove(listing.SessionCheck);
        _playerName = playerName;

        if (Create(listing, password, playerName) is { } game)
            _games.Add(game);
    }

    public void LearnNames(IReadOnlyList<string> names)
    {
        foreach (var game in _games)
            game.LearnNames(names);
    }

    public void Tick()
    {
        CloseForAnotherCharacter();

        for (var i = _games.Count - 1; i >= 0; i--)
            Update(_games[i]);
    }

    private IPropGame? Create(NearbyListing listing, string password, string playerName)
    {
        if (PropGames.Find(listing.Game) is not { } details)
            return null;

        return listing.Game switch
        {
            PropGames.SpinTheBottleKey => new SpinTheBottleGame(
                listing, details.Title, password, playerName, _bottleClient, _playerInfo, _chat),
            PropGames.EorzeaLotteryKey => new LotteryGame(
                listing, details.Title, _lotteryClient, _lotteryAccount, _nearbyGames, _propDisplay),
            _ => null,
        };
    }

    private void CloseForAnotherCharacter()
    {
        var playerName = _playerInfo.GetName();
        if (_games.Count == 0 || string.IsNullOrEmpty(playerName) || playerName == _playerName)
            return;

        CloseAll();
    }

    private void Update(IPropGame game)
    {
        var stageBefore = game.Stage;
        game.Update();

        var hasJustJoined = stageBefore == PropGameStage.Joining && game.Stage == PropGameStage.Playing;
        if (hasJustJoined)
            Joined?.Invoke(game);

        if (game.Stage == PropGameStage.Closed)
            Remove(game);
    }

    private void Remove(IPropGame game)
    {
        _games.Remove(game);
        game.Dispose();

        if (game.ClosingText.Length == 0)
            return;

        if (game.HasStarted)
            _chatGui.Print(game.ClosingText, ChatSourceTag);
        else
            _problems[game.SessionCheck] = game.ClosingText;
    }

    private void CloseAll()
    {
        foreach (var game in _games)
            game.Dispose();

        _games.Clear();
        _problems.Clear();
    }

    public void Dispose() => CloseAll();
}
