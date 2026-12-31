using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GambaWhere.Config;
using GambaWhere.Models;
using PropKit.Identity;
using PropKit.Places;
using PropKit.Table;
using PropKit.Web;

namespace GambaWhere.Services;

public sealed class NearbyGamesService : IDisposable
{
    private const double LookupSeconds = 30d;
    private const double HostSearchSeconds = 2d;
    private const double LongestSilenceSeconds = 120d;

    private readonly PropTableClient _client;
    private readonly PlaceTracker _places;
    private readonly PlayerInfoService _playerInfo;
    private readonly Configuration _config;
    private readonly List<NearbyGame> _games = [];
    private readonly HashSet<string> _seenListings = [];

    private string _place = "";
    private Task<ServiceReply<PlacesReply>>? _lookup;
    private DateTime _nextLookup = DateTime.MinValue;
    private LiveSocket<GamesMessage>? _socket;
    private DateTime _lastConnected = DateTime.MinValue;
    private DateTime _nextHostSearch = DateTime.MinValue;

    public event Action? GameFound;

    public NearbyGamesService(
        PropTableClient client, PlaceTracker places, PlayerInfoService playerInfo, Configuration config)
    {
        _client = client;
        _places = places;
        _playerInfo = playerInfo;
        _config = config;
    }

    public int Revision { get; private set; }

    public IReadOnlyList<NearbyGame> Games => _games;

    public void Tick()
    {
        if (!_config.NearbyGamesEnabled || !_playerInfo.IsLoggedIn)
        {
            LeavePlace();
            return;
        }

        FollowPlace();
        FinishLookup();
        LookUpPlaces();
        ReadMessages();
        ForgetWhenSilent();
        FindHostNames();
    }

    private void FollowPlace()
    {
        var place = _places.Hash;
        if (place == _place)
            return;

        LeavePlace();
        _place = place;
    }

    private void LeavePlace()
    {
        _place = "";
        _nextLookup = DateTime.MinValue;
        _seenListings.Clear();
        StopWatching();
    }

    private void LookUpPlaces()
    {
        var isBusy = _lookup != null || _games.Count > 0;
        if (isBusy || _place.Length == 0 || DateTime.Now < _nextLookup)
            return;

        _nextLookup = DateTime.Now.AddSeconds(LookupSeconds);
        _lookup = _client.PlacesAsync();
    }

    private void FinishLookup()
    {
        if (_lookup is not { IsCompleted: true })
            return;

        var places = _lookup.Result.Data?.Places;
        _lookup = null;
        if (places == null || _place.Length == 0)
            return;

        var hasGameHere = Contains(places, _place);
        if (hasGameHere && _socket == null)
            StartWatching();

        if (!hasGameHere && _games.Count == 0)
            StopWatching();
    }

    private void StartWatching()
    {
        _socket = _client.Watch(_place);
        _lastConnected = DateTime.Now;
    }

    private void StopWatching()
    {
        _socket?.Dispose();
        _socket = null;

        if (_games.Count == 0)
            return;

        _games.Clear();
        Revision++;
    }

    private void ReadMessages()
    {
        while (_socket != null && _socket.TryRead(out var message))
        {
            if (message!.HasClosed)
                StopWatching();
            else if (message.Data?.Games is { } listings)
                Show(listings, message.ReceivedAt);
        }
    }

    private void Show(IReadOnlyList<SharedListing> shared, DateTime receivedAt)
    {
        var ownName = _playerInfo.GetName() ?? "";
        var games = new List<NearbyGame>();
        var hasNewGame = false;

        foreach (var item in shared)
        {
            var listing = ListingConverter.FromShared(item, receivedAt);
            var before = Find(listing.Id);
            if (before != null)
                listing = listing.WithTurnsFrom(before.Listing);

            var isOwn = IdentityHash.OfPlayer(listing.Salt, ownName) == listing.Host;
            var isNew = _seenListings.Add(listing.Id);
            if (isNew && !isOwn)
                hasNewGame = true;

            games.Add(new NearbyGame(listing, isOwn, before?.HostName ?? ""));
        }

        _games.Clear();
        _games.AddRange(games);
        _nextHostSearch = DateTime.MinValue;
        Revision++;

        if (hasNewGame)
            GameFound?.Invoke();
    }

    private void ForgetWhenSilent()
    {
        if (_socket == null)
            return;

        if (_socket.IsConnected)
        {
            _lastConnected = DateTime.Now;
            return;
        }

        var secondsSilent = (DateTime.Now - _lastConnected).TotalSeconds;
        if (secondsSilent > LongestSilenceSeconds)
            StopWatching();
    }

    private void FindHostNames()
    {
        if (DateTime.Now < _nextHostSearch)
            return;

        _nextHostSearch = DateTime.Now.AddSeconds(HostSearchSeconds);

        for (var i = 0; i < _games.Count; i++)
        {
            if (_games[i].HostName.Length == 0)
                _games[i] = _games[i] with { HostName = FindHostName(_games[i].Listing) };
        }
    }

    private string FindHostName(NearbyListing listing)
    {
        foreach (var player in _playerInfo.NearbyPlayers())
        {
            if (IdentityHash.OfPlayer(listing.Salt, player.Name) == listing.Host)
                return player.Name;
        }

        return "";
    }

    private NearbyGame? Find(string listingId)
    {
        foreach (var game in _games)
        {
            if (game.Listing.Id == listingId)
                return game;
        }

        return null;
    }

    private static bool Contains(IReadOnlyList<string> places, string wanted)
    {
        foreach (var place in places)
        {
            if (place == wanted)
                return true;
        }

        return false;
    }

    public void Dispose()
    {
        _lookup = null;
        StopWatching();
    }
}
