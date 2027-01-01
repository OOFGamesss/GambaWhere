using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.Games;
using GambaWhere.Models;
using GambaWhere.Services;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;
using PropKit.Table;

namespace GambaWhere.UI.Components;

public sealed class NearbyGamesList
{
    private static readonly PropGameWording UnknownWording = new();

    private readonly NearbyGamesService _nearbyGames;
    private readonly JoinedGamesService _joinedGames;
    private readonly PlayerInfoService _playerInfo;
    private readonly Configuration _config;
    private readonly Dictionary<string, string> _typedPasswords = [];

    public event Action<IPropGame>? OpenRequested;

    public NearbyGamesList(
        NearbyGamesService nearbyGames,
        JoinedGamesService joinedGames,
        PlayerInfoService playerInfo,
        Configuration config)
    {
        _nearbyGames = nearbyGames;
        _joinedGames = joinedGames;
        _playerInfo = playerInfo;
        _config = config;
    }

    public void Draw()
    {
        if (!_config.NearbyGamesEnabled)
        {
            UiEmptyState.Draw(FontAwesomeIcon.EyeSlash, "Nearby games are switched off", "Turn them on under Settings, UI.");
            return;
        }

        if (_nearbyGames.Games.Count == 0)
        {
            UiEmptyState.Draw(
                FontAwesomeIcon.MapMarkerAlt,
                "No games here right now",
                "When somebody hosts a game in this place, it shows up here by itself.");
            return;
        }

        foreach (var nearby in _nearbyGames.Games)
            DrawGame(nearby);
    }

    private void DrawGame(NearbyGame nearby)
    {
        var listing = nearby.Listing;
        var details = PropGames.Find(listing.Game);
        var joined = _joinedGames.Find(listing);

        using var card = UiCard.Begin(
            listing.Id, CardStyle.Panel, details?.Title ?? "Something new", DescribeHost(nearby), DescribeDistance(listing));
        if (!card.Success)
            return;

        DrawStatus(nearby, joined, details?.Wording ?? UnknownWording);

        if (nearby.IsOwn)
        {
            UiText.Draw("You are hosting this one. Run it from the game's own plugin.", Tone.Muted);
            return;
        }

        if (details == null)
        {
            UiNotice.Draw("Update Gamba Where to join this game.", Tone.Warning);
            return;
        }

        if (joined != null)
            DrawJoined(joined, details.Wording);
        else
            DrawJoining(listing, details);
    }

    private void DrawJoined(IPropGame game, PropGameWording wording)
    {
        if (game.Stage == PropGameStage.Joining)
        {
            UiText.Draw("Connecting to the game...", Tone.Muted);
            if (UiButton.Draw("cancel", FontAwesomeIcon.Times, "Cancel", Variant.Secondary))
                game.Leave();

            return;
        }

        if (UiButton.Draw("open", FontAwesomeIcon.ArrowRight, wording.Open, fill: true))
            OpenRequested?.Invoke(game);
    }

    private void DrawJoining(NearbyListing listing, PropGame details)
    {
        if (listing.IsProtected)
            DrawPasswordJoin(listing, details);
        else if (UiButton.Draw("join", details.Wording.JoinIcon, details.Wording.Join, Variant.Success, fill: true))
            _joinedGames.Join(listing, "");

        var problem = _joinedGames.ProblemWith(listing);
        if (problem.Length > 0)
            UiNotice.Draw(problem, Tone.Warning);

        if (!listing.IsJoiningOpen)
            UiText.Draw(details.Wording.ClosedNote, Tone.Muted, TextSize.Small);
    }

    private void DrawPasswordJoin(NearbyListing listing, PropGame details)
    {
        var password = _typedPasswords.GetValueOrDefault(listing.Id, "");

        using var columns = UiColumns.Begin("password", [1f, 0f], 0f);
        if (UiTextField.Draw("code", details.PasswordLabel, ref password, details.PasswordLength, details.PasswordHint))
            _typedPasswords[listing.Id] = password;

        columns.NextBelowLabel();
        using var disabled = ImRaii.Disabled(password.Trim().Length == 0);
        if (UiButton.Draw("join", FontAwesomeIcon.Key, "Join", Variant.Success, tooltip: "Checks the code with the game, then joins."))
            _joinedGames.Join(listing, password);
    }

    private string DescribeDistance(NearbyListing listing)
    {
        if (listing.Props.Count == 0 || _playerInfo.GetWorldPosition() is not { } position)
            return "";

        var distance = Vector3.Distance(position, listing.Props[0].Position);
        return $"{distance:F0} yalms away";
    }

    private static void DrawStatus(NearbyGame nearby, IPropGame? joined, PropGameWording wording)
    {
        var listing = nearby.Listing;

        if (nearby.IsOwn)
            UiBadge.Status("YOUR GAME", Tone.Accent);
        else if (joined is { IsYourTurn: true })
            UiBadge.Status("YOUR TURN", Tone.Highlight);
        else if (joined is { Stage: not PropGameStage.Joining } && wording.JoinedBadge.Length > 0)
            UiBadge.Status(wording.JoinedBadge, Tone.Success);
        else if (listing.IsJoiningOpen)
            UiBadge.Status(wording.OpenBadge, Tone.Success);
        else
            UiBadge.Status(wording.ClosedBadge, Tone.Muted);

        if (wording.Summary.Length > 0)
        {
            UiText.Draw(wording.Summary);
            return;
        }

        var access = listing.IsProtected ? "Needs a code" : "Open to everyone";
        UiText.Draw($"{DescribePlayers(listing.PlayerCount)} · {access}");
    }

    private static string DescribePlayers(int count) => count switch
    {
        0 => "No players yet",
        1 => "1 player",
        _ => $"{count} players",
    };

    private static string DescribeHost(NearbyGame nearby)
    {
        if (nearby.IsOwn)
            return "Hosted by you";

        return nearby.HostName.Length > 0 ? $"Hosted by {nearby.HostName}" : "The host is out of sight";
    }
}
