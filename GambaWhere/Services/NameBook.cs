using System.Collections.Generic;
using GambaWhere.Models;
using PropKit.Identity;

namespace GambaWhere.Services;

public sealed class NameBook
{
    private readonly PlayerInfoService _playerInfo;
    private readonly string _salt;
    private readonly HashSet<string> _wanted = [];
    private readonly Dictionary<string, PlayerIdentity> _known = [];

    public NameBook(PlayerInfoService playerInfo, string salt)
    {
        _playerInfo = playerInfo;
        _salt = salt;
    }

    private bool IsMissingSomebody
    {
        get
        {
            foreach (var hash in _wanted)
            {
                if (!_known.ContainsKey(hash))
                    return true;
            }

            return false;
        }
    }

    public string HashOf(string name) => IdentityHash.OfPlayer(_salt, name);

    public void Expect(BottleState state)
    {
        _wanted.Clear();
        _wanted.UnionWith(state.Roster);
        _wanted.UnionWith([state.Host, state.Asker, state.Answerer, state.Spinner]);
        _wanted.Remove("");
    }

    public PlayerIdentity? Find(string hash) => _known.TryGetValue(hash, out var player) ? player : null;

    public bool Learn(PlayerIdentity player)
    {
        if (_wanted.Count == 0)
            return false;

        var hash = HashOf(player.Name);
        if (!_wanted.Contains(hash) || _known.ContainsKey(hash))
            return false;

        _known[hash] = player;
        return true;
    }

    public bool LearnNearby()
    {
        if (!IsMissingSomebody)
            return false;

        var hasLearnt = false;
        foreach (var player in _playerInfo.NearbyPlayers())
        {
            if (Learn(player))
                hasLearnt = true;
        }

        return hasLearnt;
    }
}
