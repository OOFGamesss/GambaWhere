using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Actions;
using GambaWhere.Models;
using GambaWhere.Services;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;
using PropKit.Props;

namespace GambaWhere.UI.Components;

public sealed class SpinTheBottlePanel
{
    private const float RosterListHeight = 200f;
    private const float RosterNumberWidth = 22f;

    private readonly PlayerTargeter _targeter;
    private readonly PropDisplayService _propDisplay;
    private readonly CustomModels _customModels;

    public SpinTheBottlePanel(PlayerTargeter targeter, PropDisplayService propDisplay, CustomModels customModels)
    {
        _targeter = targeter;
        _propDisplay = propDisplay;
        _customModels = customModels;
    }

    public void Draw(SpinTheBottleGame game)
    {
        if (game.IsYourTurn)
            DrawTurn(game);

        DrawStatus(game);
        DrawRoster(game);
    }

    private void DrawRoster(SpinTheBottleGame game)
    {
        var players = game.Mirror.Players;

        using var card = UiCard.Begin("roster", CardStyle.Feature, "Roster", "Numbered in joining order", $"{players.Count}");
        if (!card.Success)
            return;

        UiDivider.Draw();

        using (var list = UiScrollArea.Begin("list", RosterListHeight))
        {
            if (list.Success)
                DrawPlayers(game.Mirror);
        }

        DrawLeave(game);
    }

    private void DrawPlayers(SpinTheBottleMirror mirror)
    {
        if (mirror.Players.Count == 0)
        {
            UiEmptyState.Draw(FontAwesomeIcon.Users, "Nobody has joined yet", "Players appear here as they join.");
            return;
        }

        var target = _targeter.CurrentTarget();
        for (var i = 0; i < mirror.Players.Count; i++)
            DrawPlayer(mirror, i, target);
    }

    private void DrawPlayer(SpinTheBottleMirror mirror, int index, PlayerIdentity? target)
    {
        var player = mirror.Players[index];
        var isTargeted = target is { } current && current.IsSamePlayer(player);

        using var row = UiRow.BeginButton($"{index}", isTargeted);
        if (row.IsClicked)
            _targeter.Target(player);

        row.Cell($"{index + 1}", RosterNumberWidth, Tone.Muted);
        DrawTag(row, mirror, index);
        row.FittedText(player.Name, mirror.IsYou(index) ? Tone.Accent : Tone.Primary, $"Click to target {player.Name}.");
    }

    private void DrawStatus(SpinTheBottleGame game)
    {
        var mirror = game.Mirror;

        using var card = UiCard.Begin("status", CardStyle.Feature);
        if (!card.Success)
            return;

        UiBadge.Status(PhaseBadge(mirror.Phase), PhaseTone(mirror.Phase));
        UiText.Draw("Whoever was asked asks the next player", Tone.Muted, TextSize.Small);
        UiText.Draw(PhaseTitle(mirror), Tone.Primary, TextSize.Large);
        UiText.Draw(PhaseDetail(mirror), Tone.Muted);
        UiDivider.Draw();

        using (var columns = UiColumns.Begin("picks", [1f, 1f], 0f))
        {
            DrawPick("ASKING", mirror.AskerName, "Asks or dares");
            columns.Next();
            DrawPick("ANSWERING", mirror.AnswererName, "Gets asked");
        }

        if (mirror.Result is { } result)
            UiText.Draw(DescribeRoll(mirror, result), Tone.Muted, TextSize.Small);

        DrawNotices(game);
        DrawStandInNote(game);
    }

    private void DrawStandInNote(SpinTheBottleGame game)
    {
        if (!_propDisplay.IsShowingStandIn(game.SessionCheck))
            return;

        var status = _customModels.Status;
        if (status == CustomModelStatus.Waiting)
            return;

        var advice = status == CustomModelStatus.PenumbraOff
            ? "Turn on Penumbra to see it."
            : "Penumbra is not loading it. Check that its Base collection is not set to None.";

        UiText.Draw(
            $"The host is using the OOF Brew bottle. {advice} Until then, you see the Elixir bottle.",
            Tone.Muted,
            TextSize.Small);
    }

    private static void DrawTag(in UiRow.Scope row, SpinTheBottleMirror mirror, int index)
    {
        if (mirror.IsAsker(index))
        {
            row.Value("Asking", Tone.Accent, "Does the asking this round.");
            return;
        }

        if (mirror.IsAnswerer(index))
            row.Value("Answering", Tone.Highlight, "Gets asked this round.");
    }

    private static void DrawTurn(SpinTheBottleGame game)
    {
        var isAsking = game.Mirror.OwnTurn == BottleTurn.Ask;
        var title = isAsking ? $"You are asking {game.Mirror.AnswererName}" : "It is your turn to spin";

        using var card = UiCard.Begin("turn", CardStyle.Feature, title, accent: true);
        if (!card.Success)
            return;

        UiText.Draw(DescribeTurn(game.Mirror));

        if (isAsking)
            DrawPrompts(game);
        else
            DrawSpin(game);
    }

    private static void DrawSpin(SpinTheBottleGame game)
    {
        const string tooltip = "Rolls /random for you. The bottle turns once the host's plugin sees the roll.";

        using var disabled = ImRaii.Disabled(!game.CanSpin);
        if (UiButton.Draw("spin", FontAwesomeIcon.WineBottle, "Spin the Bottle", Variant.Success, ButtonSize.Large, true, tooltip))
            game.Spin();
    }

    private static void DrawPrompts(SpinTheBottleGame game)
    {
        if (game.Mirror.Prompts is not { } prompts)
            return;

        if (prompts.Channel == null)
        {
            var spill = game.DescribePrompt(prompts.Spill);
            var shake = game.DescribePrompt(prompts.Shake);
            var pop = game.DescribePrompt(prompts.Pop);
            UiText.Draw($"Stuck for ideas? Type {spill}, {shake} or {pop} in the chat the host is using.", Tone.Muted);
            return;
        }

        UiText.Draw("Stuck for ideas? Get one from the host's list:", Tone.Muted);

        using var columns = UiColumns.Begin("prompts", [1f, 1f, 1f], 0f);
        DrawPrompt(game, "spill", FontAwesomeIcon.Tint, prompts.Spill, "a question");

        columns.Next();
        DrawPrompt(game, "shake", FontAwesomeIcon.Bolt, prompts.Shake, "a dare");

        columns.Next();
        DrawPrompt(game, "pop", FontAwesomeIcon.GlassCheers, prompts.Pop, "a question or a dare");
    }

    private static void DrawPrompt(SpinTheBottleGame game, string id, FontAwesomeIcon icon, string name, string result)
    {
        var tooltip = $"Posts {game.DescribePrompt(name)} in chat for you, and the host's plugin answers with {result}.";
        if (UiButton.Draw(id, icon, TitleOf(name), fill: true, tooltip: tooltip))
            game.PostPrompt(name);
    }

    private static void DrawPick(string caption, string name, string note)
    {
        var shownName = name.Length > 0 ? name : "Nobody yet";

        UiText.Draw(caption, Tone.Muted, TextSize.Micro);
        UiText.Draw(shownName, Tone.Primary, TextSize.Heading);
        UiText.Draw(note, Tone.Muted, TextSize.Small);
    }

    private static void DrawNotices(SpinTheBottleGame game)
    {
        if (game.IsReconnecting)
            UiNotice.Draw("Lost touch with the game. Trying again, and it carries on in chat meanwhile.", Tone.Warning);

        if (game.Problem.Length > 0)
            UiNotice.Draw(game.Problem, Tone.Warning);
        else if (game.HasAskedToJoin)
            UiNotice.Draw("Asking the host to add you. You go on the roster when you are close to them.");
        else if (game.IsWaitingForJoining)
            UiNotice.Draw("You are watching. Joining is closed, and you are added when the host opens it again.");

        if (!game.CanAskToJoin)
            return;

        if (UiButton.Draw("askToJoin", FontAwesomeIcon.UserPlus, "Join Again", Variant.Success, tooltip: "Asks the host's plugin to put you back on the roster."))
            game.AskToJoin();
    }

    private static void DrawLeave(SpinTheBottleGame game)
    {
        const string tooltip = "Takes you off the host's roster and closes this tab.";
        var isLeaving = game.Stage == PropGameStage.Leaving;

        using var disabled = ImRaii.Disabled(isLeaving);
        var label = isLeaving ? "Leaving..." : "Leave Game";
        if (UiButton.Draw("leave", FontAwesomeIcon.SignOutAlt, label, Variant.Danger, fill: true, tooltip: tooltip))
            game.Leave();
    }

    private static string DescribeTurn(SpinTheBottleMirror mirror) => mirror.OwnTurn switch
    {
        BottleTurn.Ask => $"Any question or dare you like. When you are done, {mirror.NextSpinnerName} spins next.",
        _ when mirror.HasPair => $"{mirror.AskerName} is asking you. Spin when you are done, to see who you ask next.",
        _ => "The bottle picks who you get to ask.",
    };

    private static string DescribeRoll(SpinTheBottleMirror mirror, BottleResult result) =>
        result.Landed.Length > 0
            ? $"The last roll was {result.Roll}, which landed on number {result.LandedNumber}, {mirror.LandedName}."
            : $"The last roll was {result.Roll}, which landed on nobody.";

    private static string PhaseBadge(BottlePhase phase) => phase switch
    {
        BottlePhase.Announcing => "ANNOUNCING",
        BottlePhase.Joining => "JOINING OPEN",
        BottlePhase.Spinning => "SPINNING",
        BottlePhase.Landed => "LANDED",
        _ => "READY TO SPIN",
    };

    private static Tone PhaseTone(BottlePhase phase) =>
        phase is BottlePhase.Announcing or BottlePhase.Spinning ? Tone.Strong : Tone.Success;

    private static string PhaseTitle(SpinTheBottleMirror mirror) => mirror.Phase switch
    {
        BottlePhase.Announcing => "The host is posting the rules",
        BottlePhase.Joining => "Players are joining now",
        BottlePhase.Spinning => "The bottle is turning",
        BottlePhase.Landed when mirror.Result is { Landed: "" } => "The bottle went nowhere",
        _ => NextSpinTitle(mirror),
    };

    private static string NextSpinTitle(SpinTheBottleMirror mirror) =>
        mirror.HasPair
            ? $"{mirror.AskerName} asks {mirror.AnswererName}"
            : $"Who will {mirror.AskerName} ask?";

    private static string PhaseDetail(SpinTheBottleMirror mirror) => mirror.Phase switch
    {
        BottlePhase.Announcing => "Joining opens once the countdown finishes.",
        BottlePhase.Joining => $"{mirror.JoiningSecondsLeft:F0}s left to join.",
        BottlePhase.Spinning => "The result shows when it stops.",
        _ => NextSpinDetail(mirror),
    };

    private static string NextSpinDetail(SpinTheBottleMirror mirror)
    {
        var isYourSpin = mirror.OwnTurn == BottleTurn.Spin;
        if (mirror.HasPair && isYourSpin)
            return "You spin next, when you are done.";

        if (mirror.HasPair)
            return $"{mirror.NextSpinnerName} spins next, when they are done.";

        var spinner = isYourSpin ? "You spin" : $"{mirror.NextSpinnerName} spins";
        return $"{spinner} to see who gets asked.";
    }

    private static string TitleOf(string name) =>
        name.Length == 0 ? "" : $"{char.ToUpperInvariant(name[0])}{name[1..]}";
}
