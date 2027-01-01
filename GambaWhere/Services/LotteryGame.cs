using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GambaWhere.API;
using GambaWhere.Models;
using PropKit.Props;
using PropKit.Table;
using PropKit.Web;

namespace GambaWhere.Services;

public sealed class LotteryGame : IPropGame
{
    private const double UsualPollSeconds = 60d;
    private const double ResultPollSeconds = 10d;
    private const double RetrySeconds = 15d;
    private const double ShortestGapSeconds = 3d;
    private const double ShownSeconds = 2d;
    private const double LingerMinutes = 5d;
    private const string UnknownHost = "somebody out of sight";

    private readonly NearbyListing _listing;
    private readonly LotteryClient _client;
    private readonly LotteryAccount _account;
    private readonly NearbyGamesService _nearbyGames;
    private readonly PropDisplayService _propDisplay;
    private readonly LotteryTicketOrder _ticketOrder = new();
    private readonly List<int> _mains = [];

    private Task<ServiceReply<LotteryView>>? _loading;
    private DateTime _askedAt = DateTime.MinValue;
    private DateTime _shownAt = DateTime.MinValue;
    private DateTime? _goneSince;
    private bool _isRefreshWanted;
    private MachineState _machine = MachineState.Resting;

    public LotteryGame(
        NearbyListing listing,
        string title,
        LotteryClient client,
        LotteryAccount account,
        NearbyGamesService nearbyGames,
        PropDisplayService propDisplay)
    {
        _listing = listing;
        _client = client;
        _account = account;
        _nearbyGames = nearbyGames;
        _propDisplay = propDisplay;
        Title = title;
        Tickets = new LotteryTicketBook(client, account);
        Basket = new LotteryBasket(client, account, Tickets);
    }

    public LotteryTicketBook Tickets { get; }

    public LotteryBasket Basket { get; }

    public LotteryView? View { get; private set; }

    public LotteryResult? Result { get; private set; }

    public IReadOnlyList<int> Mains => _mains;

    public int? Bonus { get; private set; }

    public string SessionCheck => _listing.SessionCheck;

    public string Title { get; }

    public string HostName { get; private set; } = UnknownHost;

    public PropGameStage Stage { get; private set; } = PropGameStage.Joining;

    public bool HasStarted => View != null;

    public bool IsYourTurn => false;

    public string ClosingText { get; private set; } = "";

    public bool HasLostTouch { get; private set; }

    public bool IsMachineGone => _goneSince != null;

    public bool IsSalesOpen => View is { SalesOpen: true } view && DateTime.UtcNow < view.SalesCloseAt;

    public bool IsMixing => _machine.IsMixing;

    public bool AreAllBallsOut => _mains.Count == MachineState.MostMains && Bonus != null;

    public bool IsDrawing => !IsSalesOpen && Result == null && (IsMixing || _machine.Balls.Count > 0);

    public bool IsWaitingForResult => IsDrawing && AreAllBallsOut;

    private bool IsShown => (DateTime.UtcNow - _shownAt).TotalSeconds < ShownSeconds;

    public void Update()
    {
        if (Stage == PropGameStage.Closed)
            return;

        FollowMachine();
        ReadBalls();
        FinishLoading();
        FindResult();
        StartLoading();

        var wasBusy = Basket.IsBusy;
        Basket.Update();
        if (wasBusy && !Basket.IsBusy)
            _isRefreshWanted = true;

        Tickets.Update();
        CloseWhenGone();
    }

    public void MarkShown()
    {
        if (!IsShown)
        {
            _isRefreshWanted = true;
            Tickets.Refresh();
        }

        _shownAt = DateTime.UtcNow;
    }

    public bool IsMainOut(int number) => _mains.Contains(number);

    public LotteryHits CountHits(LotteryTicket ticket)
    {
        var mains = 0;
        foreach (var number in ticket.MainNumbers)
        {
            if (mains < LotteryBasket.MainsPerLine && IsMainOut(number))
                mains++;
        }

        return new LotteryHits(mains, Bonus == ticket.BonusNumber);
    }

    public IReadOnlyList<LotteryTicket> TicketsBestFirst(int drawId) => _ticketOrder.BestFirst(this, drawId);

    public void LearnNames(IReadOnlyList<string> names)
    {
    }

    public void Leave() => Close("");

    private void FollowMachine()
    {
        if (FindNearby() is not { } nearby)
        {
            _goneSince ??= DateTime.UtcNow;
            return;
        }

        _goneSince = null;
        if (nearby.HostName.Length > 0)
            HostName = nearby.HostName;

        foreach (var prop in nearby.Listing.Props)
        {
            if (prop.Machine is { } machine)
                _machine = machine;
        }
    }

    private NearbyGame? FindNearby()
    {
        foreach (var nearby in _nearbyGames.Games)
        {
            if (nearby.Listing.SessionCheck == SessionCheck)
                return nearby;
        }

        return null;
    }

    private void ReadBalls()
    {
        _mains.Clear();
        Bonus = null;

        foreach (var ball in _machine.Balls)
        {
            if (!_propDisplay.HasLanded(SessionCheck, ball))
                continue;

            if (MachineState.IsBonus(ball))
                Bonus = MachineState.NumberOn(ball);
            else
                _mains.Add(ball);
        }
    }

    private void FindResult()
    {
        var hadResult = Result != null;
        Result = View?.PreviousResult is { } previous && IsOut(previous) ? previous : null;

        var hasJustSettled = !hadResult && Result != null;
        if (!hasJustSettled)
            return;

        Tickets.Refresh();
        _account.RefreshWallet();
    }

    private bool IsOut(LotteryResult result)
    {
        if (!AreAllBallsOut || Bonus != result.BonusNumber)
            return false;

        foreach (var number in result.MainNumbers)
        {
            if (!_mains.Contains(number))
                return false;
        }

        return true;
    }

    private void StartLoading()
    {
        if (_loading != null || !IsLoadDue())
            return;

        _isRefreshWanted = false;
        _askedAt = DateTime.UtcNow;
        _loading = _client.CurrentAsync();

        if (!IsWaitingForResult)
            _account.RefreshWallet();
    }

    private bool IsLoadDue()
    {
        if (View == null)
            return true;

        if (!IsShown)
            return false;

        var secondsAgo = (DateTime.UtcNow - _askedAt).TotalSeconds;
        if (_isRefreshWanted)
            return secondsAgo > ShortestGapSeconds;

        if (HasLostTouch)
            return secondsAgo > RetrySeconds;

        return secondsAgo > (IsWaitingForResult ? ResultPollSeconds : UsualPollSeconds);
    }

    private void FinishLoading()
    {
        if (_loading is not { IsCompleted: true })
            return;

        var view = _loading.Result.Data;
        _loading = null;
        HasLostTouch = view == null;

        if (view != null)
            Show(view);
        else if (View == null)
            Close("The lottery server cannot be reached. Try again shortly.");
    }

    private void Show(LotteryView view)
    {
        var isAnotherDraw = View != null && View.DrawId != view.DrawId;
        if (isAnotherDraw)
            Tickets.Refresh();

        View = view;
        Stage = PropGameStage.Playing;
    }

    private void CloseWhenGone()
    {
        if (_goneSince is not { } goneSince || Basket.IsBusy)
            return;

        var minutesGone = (DateTime.UtcNow - goneSince).TotalMinutes;
        if (minutesGone > LingerMinutes)
            Close("");
    }

    private void Close(string text)
    {
        ClosingText = text;
        Stage = PropGameStage.Closed;
        Dispose();
    }

    public void Dispose() => _loading = null;
}
