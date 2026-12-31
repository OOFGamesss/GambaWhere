using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GambaWhere.Actions;
using GambaWhere.API;
using GambaWhere.Models;
using PropKit.Identity;
using PropKit.Table;
using PropKit.Web;

namespace GambaWhere.Services;

public sealed class SpinTheBottleGame : IPropGame
{
    private const double RollReplySeconds = 3d;
    private const double AskAgainSeconds = 5d;
    private const int StatusBadRequest = 400;
    private const string JoinQueued = "queued";
    private const string JoinFull = "full";
    private const string EndedFull = "full";
    private const string RollCommand = "/random";

    private readonly NearbyListing _listing;
    private readonly SpinTheBottleClient _client;
    private readonly ChatSender _chat;
    private readonly string _code;
    private readonly string _ownHash;

    private Task<ServiceReply<BottleFindReply>>? _lookup;
    private Task<ServiceReply<BottleJoinReply>>? _asking;
    private Task<ServiceReply<BottleLeaveReply>>? _leaving;
    private LiveSocket<BottleState>? _socket;
    private bool _hasOpened;
    private string _sessionId = "";
    private string _ticket = "";
    private bool _wantsToJoin = true;
    private DateTime _nextAsk = DateTime.MinValue;
    private DateTime _rolledAt = DateTime.MinValue;

    public SpinTheBottleGame(
        NearbyListing listing,
        string title,
        string code,
        string playerName,
        SpinTheBottleClient client,
        PlayerInfoService playerInfo,
        ChatSender chat)
    {
        _listing = listing;
        _client = client;
        _chat = chat;
        _code = code.Trim().ToUpperInvariant();
        Title = title;

        var names = new NameBook(playerInfo, listing.Salt);
        _ownHash = names.HashOf(playerName);
        Mirror = new SpinTheBottleMirror(names, _ownHash);
    }

    public SpinTheBottleMirror Mirror { get; }

    public string SessionCheck => _listing.SessionCheck;

    public string Title { get; }

    public string HostName => Mirror.HostName;

    public PropGameStage Stage { get; private set; } = PropGameStage.Joining;

    public bool HasStarted => Mirror.HasGame;

    public bool IsYourTurn => Stage == PropGameStage.Playing && Mirror.OwnTurn != BottleTurn.None;

    public string ClosingText { get; private set; } = "";

    public string Problem { get; private set; } = "";

    public bool IsReconnecting => HasStarted && _socket is { IsConnected: false };

    public bool HasAskedToJoin { get; private set; }

    public bool CanAskToJoin => !_wantsToJoin && !Mirror.IsOnRoster && Mirror.IsJoiningOpen;

    public bool IsWaitingForJoining => _wantsToJoin && !Mirror.IsOnRoster && !Mirror.IsJoiningOpen;

    public bool IsRollOnTheWay => (DateTime.Now - _rolledAt).TotalSeconds < RollReplySeconds;

    public bool CanSpin => !IsRollOnTheWay && Mirror.OwnTurn == BottleTurn.Spin;

    public void Update()
    {
        if (Stage == PropGameStage.Closed)
            return;

        Open();
        FinishLookup();
        ReadMessages();
        FinishAsking();
        SendLeaving();
        FinishLeaving();

        if (Stage != PropGameStage.Playing)
            return;

        Mirror.Update();
        AskWhenOpen();
    }

    public void LearnNames(IReadOnlyList<string> names) => Mirror.LearnNames(names);

    public void AskToJoin()
    {
        Problem = "";
        _wantsToJoin = true;
    }

    public void Spin()
    {
        if (!CanSpin)
            return;

        _rolledAt = DateTime.Now;
        _chat.Send(RollCommand);
    }

    public void PostPrompt(string name)
    {
        var line = DescribePrompt(name);
        var isAsking = Mirror.OwnTurn == BottleTurn.Ask;
        if (isAsking && Mirror.Prompts is { Channel: not null })
            _chat.Send(line);
    }

    public string DescribePrompt(string name)
    {
        if (Mirror.Prompts is not { } prompts)
            return "";

        var command = $"{prompts.Prefix}{name}";
        return prompts.Channel is { } channel ? $"{CommandFor(channel)} {command}" : command;
    }

    public void Leave()
    {
        if (Stage != PropGameStage.Playing)
        {
            Close("");
            return;
        }

        Problem = "";
        Stage = PropGameStage.Leaving;
    }

    private void Open()
    {
        if (_hasOpened)
            return;

        _hasOpened = true;
        if (_listing.IsProtected)
            _lookup = _client.FindByCodeAsync(_code);
        else
            Connect(_listing.SessionId);
    }

    private void Connect(string sessionId)
    {
        _sessionId = sessionId;
        _socket = _client.Follow(sessionId);
    }

    private void FinishLookup()
    {
        if (_lookup is not { IsCompleted: true })
            return;

        var reply = _lookup.Result;
        _lookup = null;

        var foundId = reply.Data?.SessionId ?? "";
        if (foundId.Length == 0)
        {
            Close(DescribeCodeProblem(reply.Status));
            return;
        }

        var isThisGame = IdentityHash.OfSession(_listing.Salt, foundId) == _listing.SessionCheck;
        if (isThisGame)
            Connect(foundId);
        else
            Close("That code belongs to a different game.");
    }

    private void ReadMessages()
    {
        while (_socket != null && _socket.TryRead(out var message))
        {
            if (message!.HasClosed)
            {
                Close(DescribeEnding(message.ClosedReason));
                return;
            }

            if (message.Data == null)
                continue;

            Mirror.Receive(message.Data, message.ReceivedAt);
            if (Stage == PropGameStage.Joining)
                Stage = PropGameStage.Playing;
        }
    }

    private void AskWhenOpen()
    {
        if (Mirror.IsOnRoster)
        {
            _wantsToJoin = false;
            HasAskedToJoin = false;
            return;
        }

        if (!Mirror.IsJoiningOpen)
        {
            HasAskedToJoin = false;
            return;
        }

        var isWaiting = HasAskedToJoin || _asking != null || DateTime.Now < _nextAsk;
        if (!_wantsToJoin || isWaiting)
            return;

        _asking = _client.JoinAsync(_sessionId, _ownHash);
    }

    private void FinishAsking()
    {
        if (_asking is not { IsCompleted: true })
            return;

        var reply = _asking.Result.Data;
        _asking = null;
        _nextAsk = DateTime.Now.AddSeconds(AskAgainSeconds);

        if (!string.IsNullOrEmpty(reply?.Ticket))
            _ticket = reply.Ticket;

        HasAskedToJoin = reply?.Status == JoinQueued;
        Problem = "";

        if (reply == null)
            Problem = "The game server cannot be reached, so the host has not been asked yet. Trying again.";

        if (reply?.Status != JoinFull)
            return;

        _wantsToJoin = false;
        Problem = "Too many players are asking to join right now. Try again in a moment.";
    }

    private void SendLeaving()
    {
        var isBusy = _asking != null || _leaving != null;
        if (Stage != PropGameStage.Leaving || isBusy)
            return;

        if (_ticket.Length == 0)
            Close(DescribeLeavingAlone());
        else
            _leaving = _client.LeaveAsync(_sessionId, _ownHash, _ticket);
    }

    private void FinishLeaving()
    {
        if (_leaving is not { IsCompleted: true })
            return;

        var reply = _leaving.Result;
        _leaving = null;

        if (reply.Data != null || reply.IsSessionGone)
        {
            Close($"You left {DescribeGame()}.");
            return;
        }

        if (reply.Status != ServiceReply<BottleLeaveReply>.NoAnswer)
        {
            Close(DescribeLeavingAlone());
            return;
        }

        Stage = PropGameStage.Playing;
        Problem = "The game server cannot be reached, so you are still on the roster. Try leaving again.";
    }

    private void Close(string text)
    {
        ClosingText = text;
        Stage = PropGameStage.Closed;
        Dispose();
    }

    private string DescribeGame() => $"{HostName}'s game of {Title}";

    private string DescribeEnding(string reason)
    {
        if (reason == EndedFull)
            return "That game has as many players watching as it can take.";

        return HasStarted ? $"{DescribeGame()} has ended." : "That game is no longer running.";
    }

    private string DescribeLeavingAlone() =>
        Mirror.IsOnRoster
            ? $"You closed {DescribeGame()}, but you are still on the roster. Ask the host to take you off."
            : $"You left {DescribeGame()}.";

    private static string DescribeCodeProblem(int status) => status switch
    {
        ServiceReply<BottleFindReply>.NotFound => "No game has that code. Check it with the host.",
        StatusBadRequest => "No game has that code. Check it with the host.",
        ServiceReply<BottleFindReply>.TooManyRequests => "That was too many tries. Wait a minute and try again.",
        _ => "The game server cannot be reached. Try again shortly.",
    };

    private static string CommandFor(PromptChannel channel) => channel switch
    {
        PromptChannel.Yell => "/y",
        PromptChannel.Shout => "/sh",
        PromptChannel.Party => "/p",
        PromptChannel.Alliance => "/a",
        PromptChannel.FreeCompany => "/fc",
        _ => "/s",
    };

    public void Dispose()
    {
        _socket?.Dispose();
        _socket = null;
        _lookup = null;
        _asking = null;
        _leaving = null;
    }
}
