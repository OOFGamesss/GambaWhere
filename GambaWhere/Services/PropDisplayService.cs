using System;
using System.Collections.Generic;
using Dalamud.Plugin.Services;
using GambaWhere.Config;
using PropKit.Places;
using PropKit.Props;
using PropKit.Sound;

namespace GambaWhere.Services;

public sealed class PropDisplayService : IDisposable
{
    private const int MostModels = 40;

    private readonly NearbyGamesService _nearbyGames;
    private readonly PlaceTracker _places;
    private readonly PropSounds _sounds;
    private readonly CustomModels _customModels;
    private readonly Configuration _config;
    private readonly IDataManager _dataManager;
    private readonly IPluginLog _log;
    private readonly List<ShownProp> _shown = [];
    private readonly List<HeardProp> _heard = [];

    private int _shownRevision = -1;

    public PropDisplayService(
        NearbyGamesService nearbyGames,
        PlaceTracker places,
        PropSounds sounds,
        CustomModels customModels,
        Configuration config,
        IDataManager dataManager,
        IPluginLog log)
    {
        _nearbyGames = nearbyGames;
        _places = places;
        _sounds = sounds;
        _customModels = customModels;
        _config = config;
        _dataManager = dataManager;
        _log = log;
    }

    public void Tick()
    {
        if (_shownRevision != _nearbyGames.Revision)
            UpdateProps();

        var isHidden = !_config.PropsEnabled || _places.IsLeaving;
        foreach (var shown in _shown)
        {
            if (isHidden)
                shown.Actor.Hide();
            else
                shown.Actor.Show(shown.Prop.Position, shown.Prop.CurrentYaw, shown.Prop.Size);
        }

        PlaySounds(isHidden);
    }

    public bool IsShowingStandIn(string sessionCheck)
    {
        foreach (var shown in _shown)
        {
            if (shown.SessionCheck == sessionCheck && shown.Actor.IsShowingStandIn)
                return true;
        }

        return false;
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
            _heard.Add(new HeardProp(shown.Key, shown.Prop));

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
            unused.Actor.Hide();
    }

    private void AddProp(string key, string sessionCheck, PlacedProp prop, List<ShownProp> before)
    {
        if (_shown.Count >= MostModels || PropKinds.Find(prop.Kind) is not { } kind)
            return;

        for (var i = 0; i < before.Count; i++)
        {
            var isSameModel = before[i].Key == key && before[i].Prop.Kind == prop.Kind;
            if (!isSameModel)
                continue;

            _shown.Add(before[i] with { Prop = prop });
            before.RemoveAt(i);
            return;
        }

        _shown.Add(new ShownProp(key, sessionCheck, prop, new PropActor(kind, _customModels, _dataManager, _log)));
    }

    private sealed record ShownProp(string Key, string SessionCheck, PlacedProp Prop, PropActor Actor);

    public void Dispose()
    {
        foreach (var shown in _shown)
            shown.Actor.Hide();

        _shown.Clear();
        _sounds.Silence();
    }
}
