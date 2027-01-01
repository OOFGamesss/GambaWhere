using System.Collections.Generic;
using System.Linq;
using GambaWhere.Models;

namespace GambaWhere.Services;

public sealed class LotteryTicketOrder
{
    private readonly List<int> _sortedForMains = [];

    private List<LotteryTicket> _sorted = [];
    private int? _sortedForBonus;
    private int _sortedForDraw;
    private int _sortedVersion = -1;

    public IReadOnlyList<LotteryTicket> BestFirst(LotteryGame game, int drawId)
    {
        if (!IsUpToDate(game, drawId))
            Sort(game, drawId);

        return _sorted;
    }

    private bool IsUpToDate(LotteryGame game, int drawId)
    {
        var hasSameTickets = _sortedForDraw == drawId && _sortedVersion == game.Tickets.Version;
        var hasSameBalls = _sortedForBonus == game.Bonus && _sortedForMains.SequenceEqual(game.Mains);
        return hasSameTickets && hasSameBalls;
    }

    private void Sort(LotteryGame game, int drawId)
    {
        _sorted = game.Tickets.For(drawId)
            .OrderByDescending(ticket => game.CountHits(ticket).Total)
            .ThenByDescending(ticket => ticket.PrizeAmount ?? 0L)
            .ThenByDescending(ticket => game.CountHits(ticket).Mains)
            .ToList();

        _sortedForMains.Clear();
        _sortedForMains.AddRange(game.Mains);
        _sortedForBonus = game.Bonus;
        _sortedForDraw = drawId;
        _sortedVersion = game.Tickets.Version;
    }
}
