using System;
using System.Collections.Generic;
using GambaWhere.Models;

namespace GambaWhere.Services;

public sealed class SpinTheBottleMirror
{
    private const string UnknownHost = "The host";
    private const string UnknownPlayer = "Somebody";
    private const double NameSearchSeconds = 1d;
    private const double SmallestClockChangeSeconds = 1d;

    private readonly NameBook _names;
    private readonly string _ownHash;
    private readonly List<PlayerIdentity> _players = [];

    private BottleState _shown = new();
    private BottleState? _latest;
    private DateTime _latestReceivedAt;
    private DateTime _nextNameSearch;
    private DateTime? _spinStartedAt;
    private DateTime? _joiningClosesAt;
    private bool _isHeldBack;

    public SpinTheBottleMirror(NameBook names, string ownHash)
    {
        _names = names;
        _ownHash = ownHash;
    }

    public bool HasGame => _latest != null;

    public BottlePhase Phase => _shown.Phase;

    public BottleResult? Result => _shown.Result;

    public BottlePrompts? Prompts => _shown.Prompts;

    public IReadOnlyList<PlayerIdentity> Players => _players;

    public string HostName { get; private set; } = UnknownHost;

    public string AskerName { get; private set; } = "";

    public string AnswererName { get; private set; } = "";

    public string NextSpinnerName { get; private set; } = "";

    public string LandedName { get; private set; } = "";

    public bool IsJoiningOpen => Phase is BottlePhase.Announcing or BottlePhase.Joining;

    public bool IsOnRoster => IsListed(_ownHash);

    public bool HasPair => _shown.Asker.Length > 0 && _shown.Answerer.Length > 0;

    public BottleTurn OwnTurn => TurnOf(_ownHash);

    public double JoiningSecondsLeft
    {
        get
        {
            if (_joiningClosesAt == null)
                return 0d;

            var timeLeft = _joiningClosesAt.Value - DateTime.Now;
            return Math.Max(0d, timeLeft.TotalSeconds);
        }
    }

    private bool IsAwaitingSpin => Phase is BottlePhase.Ready or BottlePhase.Landed;

    private string PickedSpinner
    {
        get
        {
            if (_shown.HostSpinsOnly)
                return "";

            var spinner = HasPair ? _shown.Answerer : _shown.Asker;
            return IsListed(spinner) ? spinner : "";
        }
    }

    private double SecondsSpinning
    {
        get
        {
            if (_spinStartedAt == null)
                return 0d;

            var timeSpent = DateTime.Now - _spinStartedAt.Value;
            return Math.Max(0d, timeSpent.TotalSeconds);
        }
    }

    public bool IsAsker(int index) => _shown.Asker.Length > 0 && _shown.Roster[index] == _shown.Asker;

    public bool IsAnswerer(int index) => _shown.Answerer.Length > 0 && _shown.Roster[index] == _shown.Answerer;

    public bool IsYou(int index) => _shown.Roster[index] == _ownHash;

    public void Receive(BottleState state, DateTime receivedAt)
    {
        _latest = state;
        _latestReceivedAt = receivedAt;

        _names.Expect(state);
        _names.LearnNearby();
        Show(state);
    }

    public void Update()
    {
        if (_latest == null)
            return;

        if (_isHeldBack && !IsAheadOfBottle(_latest))
            Show(_latest);

        SearchForNames();
    }

    public void LearnNames(IReadOnlyList<string> names)
    {
        var hasLearnt = false;
        foreach (var name in names)
        {
            if (_names.Learn(new PlayerIdentity(name, "")))
                hasLearnt = true;
        }

        if (hasLearnt)
            UpdateNames();
    }

    private void SearchForNames()
    {
        if (DateTime.Now < _nextNameSearch)
            return;

        _nextNameSearch = DateTime.Now.AddSeconds(NameSearchSeconds);
        if (_names.LearnNearby())
            UpdateNames();
    }

    private void Show(BottleState state)
    {
        _isHeldBack = IsAheadOfBottle(state);
        if (_isHeldBack)
            return;

        _spinStartedAt = FindSpinStart(state);
        _joiningClosesAt = FindClosingTime(state);
        _shown = state;
        UpdateNames();
    }

    private DateTime? FindSpinStart(BottleState state)
    {
        if (state.Phase != BottlePhase.Spinning)
            return null;

        var isSameSpin = Phase == BottlePhase.Spinning && _shown.SpinNumber == state.SpinNumber;
        if (isSameSpin)
            return _spinStartedAt;

        return _latestReceivedAt.AddSeconds(-state.SecondsSpinning - state.AgeSeconds);
    }

    private DateTime? FindClosingTime(BottleState state)
    {
        if (state.Phase != BottlePhase.Joining)
            return null;

        var closesAt = _latestReceivedAt.AddSeconds(state.JoiningSecondsLeft - state.AgeSeconds);
        if (_joiningClosesAt is not { } shownTime)
            return closesAt;

        var difference = Math.Abs((closesAt - shownTime).TotalSeconds);
        return difference < SmallestClockChangeSeconds ? shownTime : closesAt;
    }

    private bool IsAheadOfBottle(BottleState state)
    {
        if (Phase != BottlePhase.Spinning || state.Phase != BottlePhase.Landed)
            return false;

        var isSameSpin = state.SpinNumber == _shown.SpinNumber;
        return isSameSpin && SecondsSpinning < state.SpinSeconds;
    }

    private void UpdateNames()
    {
        _players.Clear();
        foreach (var hash in _shown.Roster)
        {
            var world = _names.Find(hash)?.World ?? "";
            _players.Add(new PlayerIdentity(NameOf(hash), world));
        }

        var spinner = PickedSpinner;
        HostName = NameOf(_shown.Host);
        AskerName = NameOf(_shown.Asker);
        AnswererName = NameOf(_shown.Answerer);
        NextSpinnerName = spinner.Length > 0 ? NameOf(spinner) : HostName;
        LandedName = NameOf(_shown.Result?.Landed ?? "");
    }

    private string NameOf(string hash)
    {
        if (hash.Length == 0)
            return "";

        if (_names.Find(hash) is { } player)
            return player.Name;

        for (var i = 0; i < _shown.Roster.Count; i++)
        {
            if (_shown.Roster[i] == hash)
                return $"Player {i + 1}";
        }

        return hash == _shown.Host ? UnknownHost : UnknownPlayer;
    }

    private BottleTurn TurnOf(string player)
    {
        if (!IsAwaitingSpin || player.Length == 0)
            return BottleTurn.None;

        if (HasPair && _shown.Asker == player)
            return BottleTurn.Ask;

        return PickedSpinner == player ? BottleTurn.Spin : BottleTurn.None;
    }

    private bool IsListed(string player)
    {
        if (player.Length == 0)
            return false;

        foreach (var listed in _shown.Roster)
        {
            if (listed == player)
                return true;
        }

        return false;
    }
}
