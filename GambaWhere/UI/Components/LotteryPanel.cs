using System;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.Models;
using GambaWhere.Services;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;
using PluginUI.Utility;
using PropKit.Props;

namespace GambaWhere.UI.Components;

public sealed partial class LotteryPanel
{
    private const int LongestPasscode = 32;
    private const string NotDrawnTooltip = "Not drawn yet";

    private readonly LotteryAccount _account;
    private readonly PropDisplayService _propDisplay;
    private readonly CustomModels _customModels;
    private readonly Configuration _config;

    private string _passcode = "";

    public LotteryPanel(
        LotteryAccount account, PropDisplayService propDisplay, CustomModels customModels, Configuration config)
    {
        _account = account;
        _propDisplay = propDisplay;
        _customModels = customModels;
        _config = config;
    }

    public void Draw(LotteryGame game)
    {
        game.MarkShown();
        if (game.View is not { } view)
            return;

        DrawStatus(game, view);

        if (game.Result is { } result)
            DrawDrawnTickets(game, result);

        if (game.IsSalesOpen)
        {
            DrawAccount(view);
            DrawBuying(game, view);
            DrawOpenTickets(game, view);
        }
        else
        {
            DrawOpenTickets(game, view);
            DrawAccount(view);
        }

        DrawClose(game);
    }

    private void DrawStatus(LotteryGame game, LotteryView view)
    {
        using var card = UiCard.Begin("status", CardStyle.Feature);
        if (!card.Success)
            return;

        DrawBadge(game);
        UiText.Draw(UiFormat.Gil(view.Pot), Tone.Primary, TextSize.Large);
        UiText.Draw($"Jackpot for draw #{view.DrawId}", Tone.Muted, TextSize.Small);
        UiText.Draw(DescribeTime(game, view));
        UiDivider.Draw();

        using (var columns = UiColumns.Begin("figures", [1f, 1f], 0f))
        {
            DrawFigure("TICKET PRICE", UiFormat.Gil(view.TicketPrice));
            columns.Next();
            DrawFigure("TICKETS SOLD", $"{view.TicketCount:N0}");
        }

        DrawBalls(game);
        DrawNotices(game);
        DrawStandInNote(game);
    }

    private void DrawStandInNote(LotteryGame game)
    {
        if (!_propDisplay.IsShowingStandIn(game.SessionCheck))
            return;

        var status = _customModels.Status;
        if (status == CustomModelStatus.Waiting)
            return;

        var advice = status == CustomModelStatus.PenumbraOff
            ? "Turn on Penumbra to see it."
            : "Penumbra is not loading it. Check that its Base collection is not set to None.";

        UiText.Draw($"The ball machine needs Penumbra. {advice} Until then, you see a table.", Tone.Muted, TextSize.Small);
    }

    private void DrawAccount(LotteryView view)
    {
        if (_account.IsSignedIn)
            DrawSignedIn(view);
        else
            DrawSignIn();
    }

    private void DrawSignIn()
    {
        using var card = UiCard.Begin("signIn", CardStyle.Feature, "Sign in to play");
        if (!card.Success)
            return;

        UiText.Draw("Use the OOF passcode that an OOF Games host gave you. It is the same one as on the OOF Games website.", Tone.Muted);

        using (var columns = UiColumns.Begin("passcode", [1f, 0f], 0f))
        {
            UiTextField.DrawPassword("passcode", "OOF passcode", ref _passcode, LongestPasscode, "OOF-XXXX-XXXX-XXXX");

            columns.NextBelowLabel();
            using var disabled = ImRaii.Disabled(_account.IsSigningIn || string.IsNullOrWhiteSpace(_passcode));
            var label = _account.IsSigningIn ? "Signing In..." : "Sign In";
            if (UiButton.Draw("signIn", FontAwesomeIcon.Key, label, Variant.Success, tooltip: "You stay signed in on this PC until you sign out. Your passcode is not saved."))
                _account.SignIn(_passcode);
        }

        if (_account.Problem.Length > 0)
            UiNotice.Draw(_account.Problem, Tone.Warning);
    }

    private void DrawSignedIn(LotteryView view)
    {
        _passcode = "";

        using var card = UiCard.Begin("account", CardStyle.Feature, "Your account");
        if (!card.Success)
            return;

        if (_account.Wallet is { } wallet)
        {
            UiText.Draw($"Signed in as {wallet.Name} @ {wallet.World}");
            UiText.Draw($"{UiFormat.Gil(wallet.Available)} to spend", Tone.Primary, TextSize.Heading);
            if (wallet.Available < view.TicketPrice)
                UiText.Draw("Trade gil to an OOF Games host to add some to your account.", Tone.Muted, TextSize.Small);
        }
        else
        {
            UiText.Draw("Loading your account...", Tone.Muted);
        }

        if (UiButton.Draw("refresh", FontAwesomeIcon.Sync, "Refresh", Variant.Secondary, tooltip: "Checks your gil again, for example after you traded some to a host."))
            _account.RefreshWallet();

        UiWrap.BeforeButton(FontAwesomeIcon.SignOutAlt, "Sign Out");
        if (UiButton.Draw("signOut", FontAwesomeIcon.SignOutAlt, "Sign Out", Variant.Secondary, tooltip: "Signs you out of the plugin on this PC. You stay signed in on the website."))
            _account.SignOut();
    }

    private static void DrawBalls(LotteryGame game)
    {
        using var balls = UiNumberBalls.Begin("drawn", "Balls drawn");
        for (var i = 0; i < LotteryBasket.MainsPerLine; i++)
        {
            if (i < game.Mains.Count)
                balls.Ball(game.Mains[i]);
            else
                balls.Empty(NotDrawnTooltip);
        }

        balls.Plus();
        if (game.Bonus is { } bonus)
            balls.Ball(bonus, Tone.Highlight);
        else
            balls.Empty(NotDrawnTooltip);
    }

    private static void DrawNotices(LotteryGame game)
    {
        if (game.Result is { } result)
            UiText.Draw(DescribeResult(result), Tone.Highlight);
        else if (game.IsWaitingForResult)
            UiText.Draw("All the balls are out. Waiting for the host to confirm the result.", Tone.Muted);

        if (game.HasLostTouch)
            UiNotice.Draw("Lost touch with the lottery server. Trying again.", Tone.Warning);

        if (game.IsMachineGone)
            UiNotice.Draw("The ball machine is no longer here, so you cannot buy tickets. This tab closes by itself in a few minutes.", Tone.Warning);
    }

    private static void DrawBadge(LotteryGame game)
    {
        if (game.IsSalesOpen)
            UiBadge.Status("TICKETS ON SALE", Tone.Success);
        else if (game.IsWaitingForResult)
            UiBadge.Status("BALLS DRAWN", Tone.Highlight);
        else if (game.IsDrawing)
            UiBadge.Status("DRAWING NOW", Tone.Highlight);
        else
            UiBadge.Status("SALES CLOSED", Tone.Muted);
    }

    private static void DrawFigure(string caption, string value)
    {
        UiText.Draw(caption, Tone.Muted, TextSize.Micro);
        UiText.Draw(value, Tone.Primary, TextSize.Heading);
    }

    private static void DrawClose(LotteryGame game)
    {
        const string tooltip = "Closes this tab. You keep your tickets, and you can open it again from the Nearby tab.";

        using var disabled = ImRaii.Disabled(game.Basket.IsBusy);
        if (UiButton.Draw("close", FontAwesomeIcon.Times, "Close the Lottery", Variant.Secondary, fill: true, tooltip: tooltip))
            game.Leave();
    }

    private static string DescribeTime(LotteryGame game, LotteryView view)
    {
        if (game.IsDrawing)
            return "The draw is under way.";

        if (game.IsSalesOpen)
            return $"Sales close {ServerTime.FormatCountdown(view.SalesCloseAt)}. The draw is on {ServerTime.FormatServerTime(view.ScheduledAt)}.";

        return DateTime.UtcNow < view.ScheduledAt
            ? $"The draw is {ServerTime.FormatCountdown(view.ScheduledAt)}."
            : "The draw starts when the host is ready.";
    }

    private static string DescribeResult(LotteryResult result) => result.JackpotWinnerCount switch
    {
        0 => $"Draw #{result.DrawId}: nobody won the jackpot, so it rolls over.",
        1 => $"Draw #{result.DrawId}: one ticket won the jackpot of {UiFormat.Gil(result.JackpotPaid)}!",
        _ => $"Draw #{result.DrawId}: {result.JackpotWinnerCount} tickets share the jackpot of {UiFormat.Gil(result.JackpotPaid)}!",
    };
}
