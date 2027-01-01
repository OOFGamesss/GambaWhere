using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GambaWhere.API;
using GambaWhere.Models;
using PropKit.Web;

namespace GambaWhere.Services;

public sealed class LotteryTicketBook
{
    private const double RetrySeconds = 15d;

    private static readonly IReadOnlyList<LotteryTicket> NoTickets = [];

    private readonly LotteryClient _client;
    private readonly LotteryAccount _account;
    private readonly Dictionary<int, List<LotteryTicket>> _byDraw = [];
    private readonly HashSet<string> _ids = [];

    private Task<ServiceReply<LotteryTickets>>? _loading;
    private string _session = "";
    private bool _isWanted;
    private int _startedLoads;
    private DateTime _nextTry = DateTime.MinValue;

    public LotteryTicketBook(LotteryClient client, LotteryAccount account)
    {
        _client = client;
        _account = account;
    }

    public bool HasLoaded => LastLoad > 0;

    public bool HasProblem { get; private set; }

    public int LastLoad { get; private set; }

    public int Version { get; private set; }

    public IEnumerable<string> Ids => _ids;

    public IReadOnlyList<LotteryTicket> For(int drawId) =>
        _byDraw.TryGetValue(drawId, out var tickets) ? tickets : NoTickets;

    public int Refresh()
    {
        _isWanted = true;
        return _startedLoads + 1;
    }

    public void Update()
    {
        FollowAccount();
        FinishLoading();
        StartLoading();
    }

    public void Add(IReadOnlyList<LotteryTicket> tickets)
    {
        Version++;
        foreach (var ticket in tickets)
        {
            if (_ids.Add(ticket.Id))
                TicketsOf(ticket.DrawId).Add(ticket);
        }
    }

    public List<LotteryTicket> FindNew(IReadOnlySet<string> knownIds)
    {
        var found = new List<LotteryTicket>();
        foreach (var tickets in _byDraw.Values)
        {
            foreach (var ticket in tickets)
            {
                if (!knownIds.Contains(ticket.Id))
                    found.Add(ticket);
            }
        }

        return found;
    }

    private void FollowAccount()
    {
        if (_session == _account.Session)
            return;

        _session = _account.Session;
        _loading = null;
        _nextTry = DateTime.MinValue;
        _isWanted = true;
        HasProblem = false;
        LastLoad = 0;
        Clear();
    }

    private void StartLoading()
    {
        var isBusy = _loading != null || DateTime.UtcNow < _nextTry;
        if (!_isWanted || isBusy || _session.Length == 0)
            return;

        _isWanted = false;
        _startedLoads++;
        _loading = _client.TicketsAsync(_session);
    }

    private void FinishLoading()
    {
        if (_loading is not { IsCompleted: true })
            return;

        var reply = _loading.Result;
        _loading = null;

        if (reply.Data is { } tickets)
        {
            HasProblem = false;
            LastLoad = _startedLoads;
            Clear();
            Add(tickets.Current);
            Add(tickets.Past);
            return;
        }

        if (reply.Status == ServiceReply<LotteryTickets>.Unauthorised)
        {
            _account.EndSession();
            return;
        }

        HasProblem = true;
        _isWanted = true;
        _nextTry = DateTime.UtcNow.AddSeconds(RetrySeconds);
    }

    private List<LotteryTicket> TicketsOf(int drawId)
    {
        if (_byDraw.TryGetValue(drawId, out var tickets))
            return tickets;

        tickets = [];
        _byDraw[drawId] = tickets;
        return tickets;
    }

    private void Clear()
    {
        Version++;
        _byDraw.Clear();
        _ids.Clear();
    }
}
