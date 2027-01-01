using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GambaWhere.API;
using GambaWhere.Models;
using PropKit.Web;

namespace GambaWhere.Services;

public sealed class LotteryBasket
{
    public const int MainsPerLine = 4;
    public const int HighestMain = 15;
    public const int HighestBonus = 5;
    public const int MostLines = 50;

    private const double CheckDelaySeconds = 3d;
    private const int StatusBadRequest = 400;
    private const int StatusServerError = 500;

    private readonly LotteryClient _client;
    private readonly LotteryAccount _account;
    private readonly LotteryTicketBook _book;
    private readonly List<LotteryLine> _lines = [];
    private readonly SortedSet<int> _pickedMains = [];

    private Task<ServiceReply<LotteryPurchase>>? _buying;
    private HashSet<string> _idsBefore = [];
    private DateTime _checkAt = DateTime.MinValue;
    private int _checkLoad;

    public LotteryBasket(LotteryClient client, LotteryAccount account, LotteryTicketBook book)
    {
        _client = client;
        _account = account;
        _book = book;
    }

    public IReadOnlyList<LotteryLine> Lines => _lines;

    public int? PickedBonus { get; private set; }

    public bool IsPickComplete => _pickedMains.Count == MainsPerLine && PickedBonus != null;

    public bool IsBuying => _buying != null;

    public bool IsChecking { get; private set; }

    public bool IsBusy => IsBuying || IsChecking;

    public LotteryNotice Notice { get; private set; } = LotteryNotice.None;

    public bool IsPicked(int main) => _pickedMains.Contains(main);

    public int RoomLeft(long ticketPrice)
    {
        var most = MostLines;
        if (_account.Wallet is { } wallet && ticketPrice > 0)
            most = (int)Math.Clamp(wallet.Available / ticketPrice, 0, MostLines);

        return Math.Max(0, most - _lines.Count);
    }

    public void TogglePick(int main)
    {
        if (_pickedMains.Remove(main) || _pickedMains.Count >= MainsPerLine)
            return;

        _pickedMains.Add(main);
    }

    public void ToggleBonus(int bonus) => PickedBonus = PickedBonus == bonus ? null : bonus;

    public void AddPicked()
    {
        if (IsBusy || _lines.Count >= MostLines || _pickedMains.Count != MainsPerLine || PickedBonus is not { } bonus)
            return;

        _lines.Add(new LotteryLine { MainNumbers = [.. _pickedMains], BonusNumber = bonus });
        _pickedMains.Clear();
        PickedBonus = null;
        Notice = LotteryNotice.None;
    }

    public void AddLuckyDips(int count)
    {
        if (IsBusy)
            return;

        for (var i = 0; i < count && _lines.Count < MostLines; i++)
            _lines.Add(CreateLuckyDip());

        Notice = LotteryNotice.None;
    }

    public void RemoveAt(int index)
    {
        if (!IsBusy && index >= 0 && index < _lines.Count)
            _lines.RemoveAt(index);
    }

    public void Buy()
    {
        var isReady = _account.IsSignedIn && _book.HasLoaded && _lines.Count > 0;
        if (IsBusy || !isReady)
            return;

        Notice = LotteryNotice.None;
        _idsBefore = [.. _book.Ids];
        _buying = _client.BuyAsync(_account.Session, [.. _lines]);
    }

    public void Update()
    {
        FinishBuying();
        CheckPurchase();
    }

    private void FinishBuying()
    {
        if (_buying is not { IsCompleted: true })
            return;

        var reply = _buying.Result;
        _buying = null;

        if (reply.Data is { } purchase)
        {
            Celebrate(purchase);
            return;
        }

        var isUnclear = reply.Status is < StatusBadRequest or >= StatusServerError;
        if (isUnclear)
        {
            BeginCheck();
            return;
        }

        Notice = new LotteryNotice(DescribeRefusal(reply.Status), true);
        if (reply.Status == ServiceReply<LotteryPurchase>.Unauthorised)
            _account.EndSession();
    }

    private void Celebrate(LotteryPurchase purchase)
    {
        var count = purchase.Tickets.Count;
        Notice = new LotteryNotice($"You bought {Count(count)} for draw #{purchase.DrawId}. Good luck!", false);
        _lines.Clear();
        _account.LearnAvailable(purchase.Available);
        _book.Add(purchase.Tickets);
        _book.Refresh();
    }

    private void BeginCheck()
    {
        IsChecking = true;
        _checkLoad = 0;
        _checkAt = DateTime.UtcNow.AddSeconds(CheckDelaySeconds);
        Notice = new LotteryNotice("The lottery server did not answer. Checking whether your tickets were bought...", true);
    }

    private void CheckPurchase()
    {
        if (!IsChecking)
            return;

        if (!_account.IsSignedIn)
        {
            EndCheck("You were signed out before your tickets could be checked. Sign in, then look at your tickets before you buy these again.");
            return;
        }

        if (DateTime.UtcNow < _checkAt)
            return;

        if (_checkLoad == 0)
            _checkLoad = _book.Refresh();

        if (_book.LastLoad < _checkLoad)
            return;

        if (!WasBought())
        {
            EndCheck("The lottery server did not answer, and these tickets are not in your list. Look at your tickets and your gil before you buy them again.");
            return;
        }

        IsChecking = false;
        Notice = new LotteryNotice($"The lottery server was slow to answer, but you did buy {Count(_lines.Count)}. Good luck!", false);
        _lines.Clear();
        _account.RefreshWallet();
    }

    private void EndCheck(string text)
    {
        IsChecking = false;
        Notice = new LotteryNotice(text, true);
    }

    private bool WasBought()
    {
        var newTickets = _book.FindNew(_idsBefore);
        foreach (var line in _lines)
        {
            if (!TakeMatch(newTickets, line))
                return false;
        }

        return true;
    }

    private static bool TakeMatch(List<LotteryTicket> tickets, LotteryLine line)
    {
        for (var i = 0; i < tickets.Count; i++)
        {
            if (!IsSameLine(tickets[i], line))
                continue;

            tickets.RemoveAt(i);
            return true;
        }

        return false;
    }

    private static bool IsSameLine(LotteryTicket ticket, LotteryLine line)
    {
        if (ticket.BonusNumber != line.BonusNumber || ticket.MainNumbers.Count != line.MainNumbers.Count)
            return false;

        foreach (var number in line.MainNumbers)
        {
            if (!Contains(ticket.MainNumbers, number))
                return false;
        }

        return true;
    }

    private static bool Contains(IReadOnlyList<int> numbers, int wanted)
    {
        foreach (var number in numbers)
        {
            if (number == wanted)
                return true;
        }

        return false;
    }

    private static LotteryLine CreateLuckyDip()
    {
        var mains = new SortedSet<int>();
        while (mains.Count < MainsPerLine)
            mains.Add(Random.Shared.Next(1, HighestMain + 1));

        return new LotteryLine { MainNumbers = [.. mains], BonusNumber = Random.Shared.Next(1, HighestBonus + 1) };
    }

    private static string Count(int tickets) => tickets == 1 ? "1 ticket" : $"{tickets} tickets";

    private static string DescribeRefusal(int status) => status switch
    {
        ServiceReply<LotteryPurchase>.Unauthorised => "Nothing was bought, because you are signed out. Your basket is still here.",
        LotteryClient.NotEnoughGil => "Nothing was bought, because you do not have enough gil for these tickets.",
        LotteryClient.Banned => "Nothing was bought, because this account cannot be used right now. Ask an OOF Games host about it.",
        LotteryClient.SalesClosed => "Nothing was bought, because ticket sales have just closed.",
        ServiceReply<LotteryPurchase>.TooManyRequests => "Nothing was bought. That was too many purchases in a row, so wait a minute and try again.",
        _ => "Nothing was bought, because the lottery server refused these tickets. Try again, or buy them on the OOF Games website.",
    };
}
