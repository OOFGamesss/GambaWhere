using System;
using System.Collections.Generic;

namespace GambaWhere.Models;

public sealed record LotteryView
{
    public int DrawId { get; init; }

    public DateTime ScheduledAt { get; init; }

    public DateTime SalesCloseAt { get; init; }

    public bool SalesOpen { get; init; }

    public long Pot { get; init; }

    public long TicketPrice { get; init; }

    public int TicketCount { get; init; }

    public LotteryResult? PreviousResult { get; init; }
}

public sealed record LotteryResult
{
    public int DrawId { get; init; }

    public IReadOnlyList<int> MainNumbers { get; init; } = [];

    public int BonusNumber { get; init; }

    public long JackpotPaid { get; init; }

    public int JackpotWinnerCount { get; init; }
}

public sealed record LotteryLine
{
    public IReadOnlyList<int> MainNumbers { get; init; } = [];

    public int BonusNumber { get; init; }
}

public sealed record LotteryTicket
{
    public string Id { get; init; } = "";

    public int DrawId { get; init; }

    public IReadOnlyList<int> MainNumbers { get; init; } = [];

    public int BonusNumber { get; init; }

    public long? PrizeAmount { get; init; }
}

public readonly record struct LotteryHits(int Mains, bool HasBonus)
{
    public int Total => HasBonus ? Mains + 1 : Mains;
}

public sealed record LotteryTickets
{
    public IReadOnlyList<LotteryTicket> Current { get; init; } = [];

    public IReadOnlyList<LotteryTicket> Past { get; init; } = [];
}

public sealed record LotteryWallet
{
    public string Name { get; init; } = "";

    public string World { get; init; } = "";

    public long Available { get; init; }
}

public sealed record LotteryPurchase
{
    public int DrawId { get; init; }

    public IReadOnlyList<LotteryTicket> Tickets { get; init; } = [];

    public long Available { get; init; }
}

public sealed record LotterySignIn(LotteryWallet Wallet, string Session);

public sealed record LotterySignInRequest(string Token, string Client);

public sealed record LotteryPurchaseRequest(IReadOnlyList<LotteryLine> Lines);

public readonly record struct LotteryNotice(string Text, bool IsProblem)
{
    public static readonly LotteryNotice None = new("", false);
}
