using System;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Models;
using GambaWhere.Services;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;
using PluginUI.Utility;

namespace GambaWhere.UI.Components;

public sealed partial class LotteryPanel
{
    private const float TicketWidth = 180f;
    private const int MostColumns = 2;
    private const float BasketHeight = 200f;

    private int _luckyDips = 1;

    private void DrawBuying(LotteryGame game, LotteryView view)
    {
        if (!_account.IsSignedIn || game.IsMachineGone)
            return;

        using var card = UiCard.Begin("buying", CardStyle.Feature, "Buy tickets", "Pick 4 numbers and a bonus, or let luck decide");
        if (!card.Success)
            return;

        using (ImRaii.Disabled(game.Basket.IsBusy))
        {
            DrawPicker(game.Basket, view);
            DrawLuckyDips(game.Basket, view);
        }

        UiDivider.Draw();
        DrawBasket(game, view);

        if (game.Basket.Notice.Text.Length > 0)
            UiNotice.Draw(game.Basket.Notice.Text, game.Basket.Notice.IsProblem ? Tone.Warning : Tone.Success);
    }

    private void DrawLuckyDips(LotteryBasket basket, LotteryView view)
    {
        var room = basket.RoomLeft(view.TicketPrice);
        var most = Math.Max(1, room);
        _luckyDips = Math.Clamp(_luckyDips, 1, most);

        using var disabled = ImRaii.Disabled(room == 0);
        using var columns = UiColumns.Begin("luckyDips", [1f, 0f], 0f);
        UiNumberField.Draw("count", "Lucky dips", ref _luckyDips, 1, most, "Tickets with random numbers.");

        columns.NextBelowLabel();
        if (UiButton.Draw("addLuckyDips", FontAwesomeIcon.Dice, "Add", Variant.Secondary, tooltip: "Adds this many random tickets to your basket."))
            basket.AddLuckyDips(_luckyDips);
    }

    private static void DrawPicker(LotteryBasket basket, LotteryView view)
    {
        using (var mains = UiNumberBalls.Begin("mains", "Your 4 numbers"))
        {
            for (var number = 1; number <= LotteryBasket.HighestMain; number++)
            {
                if (mains.Pick(number, basket.IsPicked(number)))
                    basket.TogglePick(number);
            }
        }

        using (var bonuses = UiNumberBalls.Begin("bonuses", "Your bonus number"))
        {
            for (var number = 1; number <= LotteryBasket.HighestBonus; number++)
            {
                if (bonuses.Pick(number, basket.PickedBonus == number, Tone.Highlight))
                    basket.ToggleBonus(number);
            }
        }

        var hasRoom = basket.RoomLeft(view.TicketPrice) > 0;
        using var disabled = ImRaii.Disabled(!hasRoom || !basket.IsPickComplete);
        if (UiButton.Draw("addTicket", FontAwesomeIcon.Plus, "Add to Basket", fill: true))
            basket.AddPicked();
    }

    private static void DrawBasket(LotteryGame game, LotteryView view)
    {
        var basket = game.Basket;
        if (basket.Lines.Count == 0)
        {
            UiText.Draw(DescribeEmptyBasket(basket, view), Tone.Muted);
            return;
        }

        DrawLines(basket);
        DrawFullNote(basket, view);

        var isReady = game.Tickets.HasLoaded && !basket.IsBusy;
        using var disabled = ImRaii.Disabled(!isReady);
        if (UiButton.Draw("buy", FontAwesomeIcon.ShoppingCart, DescribeBuy(game, view), Variant.Success, ButtonSize.Large, true, "Takes the gil from your OOF Games account straight away."))
            basket.Buy();
    }

    private static void DrawLines(LotteryBasket basket)
    {
        using var tiles = UiTiles.Begin("basket", TicketWidth, MostColumns, "Your basket", BasketHeight);
        if (!tiles.Success)
            return;

        var removed = -1;
        for (var i = 0; i < basket.Lines.Count; i++)
        {
            using var tile = tiles.Tile($"{i}");
            if (tile.IsHidden)
                continue;

            using (ImRaii.Disabled(basket.IsBusy))
            {
                if (tile.Action("remove", FontAwesomeIcon.Times, "Take this ticket out of your basket."))
                    removed = i;
            }

            var line = basket.Lines[i];
            using var balls = UiNumberBalls.Begin("numbers", size: BallSize.Small);
            DrawNumbers(balls, line.MainNumbers, line.BonusNumber, null);
        }

        basket.RemoveAt(removed);
    }

    private static void DrawFullNote(LotteryBasket basket, LotteryView view)
    {
        if (basket.IsBusy || basket.RoomLeft(view.TicketPrice) > 0)
            return;

        var note = basket.Lines.Count >= LotteryBasket.MostLines
            ? $"You can buy {LotteryBasket.MostLines} tickets at a time."
            : "That is all the gil in your account.";
        UiText.Draw(note, Tone.Muted);
    }

    private static string DescribeEmptyBasket(LotteryBasket basket, LotteryView view) =>
        basket.RoomLeft(view.TicketPrice) > 0
            ? "Your basket is empty."
            : $"You need {UiFormat.Gil(view.TicketPrice)} in your account for a ticket.";

    private static string DescribeBuy(LotteryGame game, LotteryView view)
    {
        var basket = game.Basket;
        if (basket.IsBuying)
            return "Buying...";

        if (basket.IsChecking)
            return "Checking...";

        if (!game.Tickets.HasLoaded)
            return "Loading your tickets...";

        var count = basket.Lines.Count;
        var tickets = count == 1 ? "1 Ticket" : $"{count} Tickets";
        return $"Buy {tickets} for {UiFormat.Gil(count * view.TicketPrice)}";
    }
}
