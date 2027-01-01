using System.Collections.Generic;
using GambaWhere.Models;
using GambaWhere.Services;
using PluginUI.Components;
using PluginUI.Theme;
using PluginUI.Utility;

namespace GambaWhere.UI.Components;

public sealed partial class LotteryPanel
{
    private const float TicketsHeight = 320f;

    private static readonly string[] HitTexts =
        ["No hits yet", "1 ball hit!", "2 balls hit!", "3 balls hit!", "4 balls hit!", "5 balls hit!"];

    private void DrawDrawnTickets(LotteryGame game, LotteryResult result)
    {
        if (!_account.IsSignedIn)
            return;

        var tickets = game.Tickets.For(result.DrawId);
        using var card = UiCard.Begin("drawnTickets", CardStyle.Feature, $"Your tickets in draw #{result.DrawId}", detail: $"{tickets.Count}");
        if (!card.Success)
            return;

        if (DrawNoTickets(game, tickets, "You had no tickets in this draw."))
            return;

        DrawWinnings(tickets);
        DrawOrderChoice();
        DrawTickets("drawn", game, _config.LotteryBestFirst ? game.TicketsBestFirst(result.DrawId) : tickets, true);
    }

    private void DrawOpenTickets(LotteryGame game, LotteryView view)
    {
        if (!_account.IsSignedIn)
            return;

        var tickets = game.Tickets.For(view.DrawId);
        using var card = UiCard.Begin("openTickets", CardStyle.Feature, $"Your tickets for draw #{view.DrawId}", detail: $"{tickets.Count}");
        if (!card.Success)
            return;

        if (DrawNoTickets(game, tickets, "You have no tickets for this draw yet."))
            return;

        DrawOrderChoice();

        var showsBestFirst = game.IsDrawing && _config.LotteryBestFirst;
        DrawTickets("open", game, showsBestFirst ? game.TicketsBestFirst(view.DrawId) : tickets, game.IsDrawing);
    }

    private void DrawOrderChoice()
    {
        using var choice = UiSegments.Begin("order", "");
        if (choice.Option("As bought", !_config.LotteryBestFirst, tooltip: "Your newest tickets come first."))
            SetBestFirst(false);

        if (choice.Option("Best first", _config.LotteryBestFirst, tooltip: "The tickets with the most balls hit come first. They move up as the balls are drawn."))
            SetBestFirst(true);
    }

    private void SetBestFirst(bool bestFirst)
    {
        _config.LotteryBestFirst = bestFirst;
        _config.Save();
    }

    private static bool DrawNoTickets(LotteryGame game, IReadOnlyList<LotteryTicket> tickets, string noneText)
    {
        if (game.Tickets.HasProblem)
            UiNotice.Draw("Your tickets could not be loaded. Trying again.", Tone.Warning);

        if (tickets.Count > 0)
            return false;

        var text = game.Tickets.HasLoaded ? noneText : "Loading your tickets...";
        UiText.Draw(text, Tone.Muted);
        return true;
    }

    private static void DrawWinnings(IReadOnlyList<LotteryTicket> tickets)
    {
        if (!HaveAllPrizes(tickets))
        {
            UiText.Draw("Checking your prizes...", Tone.Muted);
            return;
        }

        var winnings = SumPrizes(tickets);
        if (winnings > 0)
            UiNotice.Draw($"You won {UiFormat.Gil(winnings)}! It is in your account.", Tone.Success);
        else
            UiText.Draw("No prizes this time.", Tone.Muted);
    }

    private static void DrawTickets(string id, LotteryGame game, IReadOnlyList<LotteryTicket> tickets, bool comparesBalls)
    {
        using var tiles = UiTiles.Begin(id, TicketWidth, MostColumns, maximumHeight: TicketsHeight);
        if (!tiles.Success)
            return;

        foreach (var ticket in tickets)
        {
            var hasWon = ticket.PrizeAmount > 0;
            using var tile = hasWon ? tiles.Tile(ticket.Id, Tone.Highlight) : tiles.Tile(ticket.Id);
            if (tile.IsHidden)
                continue;

            using (var balls = UiNumberBalls.Begin("numbers", size: BallSize.Small, centred: true))
                DrawNumbers(balls, ticket.MainNumbers, ticket.BonusNumber, comparesBalls ? game : null);

            if (comparesBalls)
                DrawOutcome(tile, ticket, game.CountHits(ticket));
        }
    }

    private static void DrawOutcome(in UiTiles.TileScope tile, LotteryTicket ticket, LotteryHits hits)
    {
        if (ticket.PrizeAmount is not { } prize)
        {
            tile.Text(HitTexts[hits.Total], hits.Total > 0 ? Tone.Success : Tone.Muted);
            return;
        }

        if (prize == 0)
        {
            tile.Text("No prize", Tone.Muted);
            return;
        }

        tile.Text(DescribeWin(hits), Tone.Primary);
        tile.Text(UiFormat.Gil(prize), Tone.Highlight);
    }

    private static void DrawNumbers(in UiNumberBalls.Scope balls, IReadOnlyList<int> mains, int bonus, LotteryGame? drawn)
    {
        foreach (var number in mains)
            balls.Ball(number, Tone.Strong, drawn != null && drawn.IsMainOut(number));

        balls.Ball(bonus, Tone.Highlight, drawn != null && drawn.Bonus == bonus);
    }

    private static bool HaveAllPrizes(IReadOnlyList<LotteryTicket> tickets)
    {
        foreach (var ticket in tickets)
        {
            if (ticket.PrizeAmount == null)
                return false;
        }

        return true;
    }

    private static long SumPrizes(IReadOnlyList<LotteryTicket> tickets)
    {
        var total = 0L;
        foreach (var ticket in tickets)
            total += ticket.PrizeAmount ?? 0L;

        return total;
    }

    private static string DescribeWin(LotteryHits hits) => (hits.Mains, hits.HasBonus) switch
    {
        (4, true) => "JACKPOT!",
        (4, false) => "Match 4",
        (3, true) => "Match 3 + Bonus",
        (3, false) => "Match 3",
        (2, true) => "Match 2 + Bonus",
        _ => "Winner",
    };
}
