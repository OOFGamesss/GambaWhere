using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Plugin.Services;
using GambaWhere.Config;
using PropKit.Places;
using PropKit.Props;
using PropKit.Sound;

namespace GambaWhere.Services;

public sealed class PropDisplayService : IDisposable
{
    private const int MostModels = 64;
    private const int MostAnimated = 2;
    private const float AnimatedReach = 40f;

    private readonly NearbyGamesService _nearbyGames;
    private readonly PlaceTracker _places;
    private readonly PlayerInfoService _playerInfo;
    private readonly PropSounds _sounds;
    private readonly CustomModels _customModels;
    private readonly Configuration _config;
    private readonly IDataManager _dataManager;
    private readonly IPluginLog _log;
    private readonly List<ShownProp> _shown = [];
    private readonly List<ShownProp> _animated = [];
    private readonly List<HeardProp> _heard = [];

    private int _shownRevision = -1;

    public PropDisplayService(
        NearbyGamesService nearbyGames,
        PlaceTracker places,
        PlayerInfoService playerInfo,
        PropSounds sounds,
        CustomModels customModels,
        Configuration config,
        IDataManager dataManager,
        IPluginLog log)
    {
        _nearbyGames = nearbyGames;
        _places = places;
        _playerInfo = playerInfo;
        _sounds = sounds;
        _customModels = customModels;
        _config = config;
        _dataManager = dataManager;
        _log = log;
    }

    public void Tick(float elapsed)
    {
        if (_shownRevision != _nearbyGames.Revision)
            UpdateProps();

        var isHidden = !_config.PropsEnabled || _places.IsLeaving;
        ChooseAnimated();
        foreach (var shown in _shown)
        {
            if (isHidden)
                shown.Hide();
            else
                shown.Show(elapsed, _animated.Contains(shown));
        }

        PlaySounds(isHidden);
    }

    public bool IsShowingStandIn(string sessionCheck)
    {
        foreach (var shown in _shown)
        {
            if (shown.SessionCheck == sessionCheck && shown.IsShowingStandIn)
                return true;
        }

        return false;
    }

    public bool HasLanded(string sessionCheck, int ball)
    {
        foreach (var shown in _shown)
        {
            if (shown.SessionCheck == sessionCheck && !shown.HasLanded(ball))
                return false;
        }

        return true;
    }

    private void ChooseAnimated()
    {
        _animated.Clear();
        if (_playerInfo.GetWorldPosition() is not { } position)
            return;

        while (_animated.Count < MostAnimated && FindNearestMachine(position) is { } nearest)
            _animated.Add(nearest);
    }

    private ShownProp? FindNearestMachine(Vector3 position)
    {
        ShownProp? nearest = null;
        var nearestDistance = AnimatedReach;

        foreach (var shown in _shown)
        {
            if (!shown.HasMovingParts || _animated.Contains(shown))
                continue;

            var distance = Vector3.Distance(position, shown.Prop.Position);
            if (distance > nearestDistance)
                continue;

            nearest = shown;
            nearestDistance = distance;
        }

        return nearest;
    }

    private void PlaySounds(bool isHidden)
    {
        if (isHidden)
        {
            _sounds.Silence();
            return;
        }

        _heard.Clear();
        foreach (var shown in _shown)
            _heard.Add(shown.Hear());

        var volume = _config.PropSoundEnabled ? _config.PropSoundVolume / 100f : 0f;
        _sounds.Update(_heard, volume);
    }

    private void UpdateProps()
    {
        _shownRevision = _nearbyGames.Revision;
        var before = new List<ShownProp>(_shown);
        _shown.Clear();

        foreach (var game in _nearbyGames.Games)
        {
            if (game.IsOwn)
                continue;

            for (var i = 0; i < game.Listing.Props.Count; i++)
                AddProp($"{game.Listing.Id}/{i}", game.Listing.SessionCheck, game.Listing.Props[i], before);
        }

        foreach (var unused in before)
            unused.Hide();
    }

    private void AddProp(string key, string sessionCheck, PlacedProp prop, List<ShownProp> before)
    {
        if (PropKinds.Find(prop.Kind) is not { } kind || CountModels() + kind.PartCount > MostModels)
            return;

        for (var i = 0; i < before.Count; i++)
        {
            var isSameModel = before[i].Key == key && before[i].Prop.Kind == prop.Kind;
            if (!isSameModel)
                continue;

            before[i].Prop = prop;
            _shown.Add(before[i]);
            before.RemoveAt(i);
            return;
        }

        _shown.Add(new ShownProp(key, sessionCheck, prop, kind, _customModels, _dataManager, _log));
    }

    private int CountModels()
    {
        var count = 0;
        foreach (var shown in _shown)
            count += shown.ModelCount;

        return count;
    }

    public void Dispose()
    {
        foreach (var shown in _shown)
            shown.Hide();

        _shown.Clear();
        _sounds.Silence();
    }
}
