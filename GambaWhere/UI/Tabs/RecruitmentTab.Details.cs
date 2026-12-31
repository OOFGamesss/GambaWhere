using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using GambaWhere.Models;
using GambaWhere.UI.CardEffects;
using GambaWhere.UI.Components;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

internal sealed partial class RecruitmentTab
{
    private const string DetailsPopup = "details";
    private const string ProfilePopupId = "profile";

    private string? _detailsId;
    private bool _openDetailsRequested;
    private string? _profilePopupPostId;
    private bool _openProfileRequested;

    private void DrawDetailsPopup()
    {
        if (_openDetailsRequested)
        {
            EffectDialog.Open(DetailsPopup);
            _openDetailsRequested = false;
        }

        var post = FindPost(_detailsId);
        var effect = post == null ? CardEffectType.None : GetCardEffect(post);
        using var dialog = EffectDialog.BeginWithFoil(DetailsPopup, effect, _imageService);
        if (!dialog.Success)
            return;

        if (post == null)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        DrawDetailsHeading(post);
        UiDivider.Draw();
        DrawDescriptionSection(post.Description);
        DrawInfoSection(post);
        DrawAvailabilitySection(post.Schedule);
        DrawContactSection(post);
    }

    private void DrawDetailsHeading(RecruitmentPost post)
    {
        var subtitle = post.DataCentre;
        if (_isVenue)
            subtitle = $"{post.DataCentre}  -  Posted by {FormatNameWorld(post.PosterCharacter)}";

        using var list = UiList.Begin();
        UiText.Draw(TitleFor(post), Tone.Accent, TextSize.Heading);
        UiText.Draw(subtitle, Tone.Muted);
    }

    private void DrawInfoSection(RecruitmentPost post)
    {
        using var list = UiList.Begin();
        DrawSectionHeading("Info");
        DrawDetailLine("bank", _isVenue ? "Bank offered" : "Bank wanted", post.Bank ? "Yes" : "No");
        DrawDetailLine("audience", "Audience", post.Nsfw);
        DrawDetailGames(post.Games);

        if (!_isVenue && post.CompanionPlugins.Count > 0)
            DrawDetailLine("plugins", "Companion plugins", string.Join(", ", post.CompanionPlugins));
    }

    private void DrawDetailGames(List<string> games)
    {
        using var columns = UiColumns.Begin("games", [1f, 2f], 0f);
        UiText.Draw(_isVenue ? "Games needed" : "Games offered", Tone.Muted);
        columns.Next();

        if (games.Count == 0)
            UiText.Draw("None listed.", Tone.Disabled);
        else
            GamePill.DrawList(games, ImGui.GetContentRegionAvail().X);
    }

    private void DrawContactSection(RecruitmentPost post)
    {
        using (UiList.Begin())
        {
            DrawSectionHeading("Contact");
            if (!string.IsNullOrWhiteSpace(post.Discord))
                DrawDiscord(post.Discord);
        }

        if (UiButton.Draw("contact", FontAwesomeIcon.CommentDots, "Contact (copy /tell)"))
            CopyTellToClipboard(post.PosterCharacter);
    }

    private void DrawProfilePopup()
    {
        var post = _isVenue ? null : FindPost(_profilePopupPostId);
        var data = post == null
            ? null
            : new ProfilePopup.Data
            {
                DisplayName = FormatNameWorld(post.PosterCharacter),
                ProfileImageUrl = post.ProfileImageUrl,
                Bio = post.Bio,
                PreferredGames = post.PreferredGames,
                Booster = post.Booster,
                BorderStyle = post.BorderStyle,
                CardEffectStyle = post.CardEffectStyle,
            };

        ProfilePopup.Draw(ProfilePopupId, ref _openProfileRequested, _imageService, data);
    }

    private RecruitmentPost? FindPost(string? postId)
    {
        if (postId == null)
            return null;

        foreach (var post in _posts)
        {
            if (post.Id == postId)
                return post;
        }

        return null;
    }

    private static void DrawDescriptionSection(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return;

        using var list = UiList.Begin();
        DrawSectionHeading("Description");
        UiText.Draw(description);
    }

    private static void DrawAvailabilitySection(List<RecruitmentScheduleEntry> schedule)
    {
        using var list = UiList.Begin();
        DrawSectionHeading("Availability (Server Time)");
        if (schedule.Count == 0)
        {
            UiText.Draw("Not specified.", Tone.Disabled);
            return;
        }

        foreach (var entry in schedule)
            UiText.Draw($"{FormatEntry(entry)} ST", Tone.Primary);
    }

    private static void DrawDiscord(string discord)
    {
        UiText.Draw("Discord", Tone.Muted);
        if (!IsDiscordLink(discord))
        {
            if (UiButton.Draw("copyDiscord", FontAwesomeIcon.Copy, discord, Variant.Secondary, tooltip: "Click to copy"))
                ImGui.SetClipboardText(discord);

            return;
        }

        var hasScheme = discord.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        var url = hasScheme ? discord : $"https://{discord}";
        if (UiButton.Draw("openDiscord", FontAwesomeIcon.ExternalLinkAlt, discord, Variant.Secondary, tooltip: $"Open in browser:\n{url}"))
            OpenBrowser.TryOpen(url);
    }

    private static bool IsDiscordLink(string discord) =>
        discord.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || discord.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || discord.Contains("discord.gg", StringComparison.OrdinalIgnoreCase)
        || discord.Contains("discord.com", StringComparison.OrdinalIgnoreCase);

    private static void DrawSectionHeading(string text) => UiText.Draw(text, Tone.Accent);

    private static void DrawDetailLine(string id, string label, string value)
    {
        using var columns = UiColumns.Begin(id, [1f, 2f], 0f);
        UiText.Draw(label, Tone.Muted);
        columns.Next();
        UiText.Draw(value, Tone.Primary);
    }

    private static string FormatEntry(RecruitmentScheduleEntry entry) =>
        $"{entry.Day} {entry.StartHour:00}:{entry.StartMinute:00}-{entry.EndHour:00}:{entry.EndMinute:00}";
}
