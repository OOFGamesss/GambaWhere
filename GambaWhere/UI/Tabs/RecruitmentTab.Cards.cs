using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Models;
using GambaWhere.UI.CardEffects;
using GambaWhere.UI.Components;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

internal sealed partial class RecruitmentTab
{
    private const float MinimumCardWidth = 340f;
    private const float CardPictureSize = 48f;
    private const float PillGap = 6f;
    private const int DescriptionLines = 2;

    private static readonly float[] CardWeights = [1f, 1f, 1f, 1f, 1f, 1f];

    private string BankBadgeText => _isVenue ? "Bank Offered" : "Bank Wanted";

    private void DrawCards()
    {
        var posts = _posts;
        var columnCount = CountCardColumns();
        for (var first = 0; first < posts.Count; first += columnCount)
            DrawCardRow(posts, first, columnCount);
    }

    private void DrawCardRow(List<RecruitmentPost> posts, int first, int columnCount)
    {
        using var id = ImRaii.PushId(first);
        using var columns = UiColumns.Begin("cards", CardWeights.AsSpan(0, columnCount), 0f);
        var end = Math.Min(first + columnCount, posts.Count);

        for (var i = first; i < end; i++)
        {
            if (i > first)
                columns.Next();

            DrawCard(posts[i]);
        }
    }

    private void DrawCard(RecruitmentPost post)
    {
        var effect = GetCardEffect(post);
        using var card = EffectCard.Begin(post.Id, effect, post.Id, _imageService, stretch: true);
        if (!card.Success)
            return;

        DrawCardHeading(post);
        DrawCardDescription(post.Description);
        DrawCardGames(post.Games);

        using var footer = card.BeginFooter();
        DrawCardActions(post);
    }

    private void DrawCardHeading(RecruitmentPost post)
    {
        using var columns = UiColumns.Begin("heading", [1f, 0f], 0f);
        DrawCardPicture(post);

        var hasProfile = !_isVenue && HasRecruitmentProfile(post);
        var tooltip = hasProfile ? "View profile" : string.Empty;
        if (CardHeading.DrawBesidePicture(TitleFor(post), post.DataCentre, tooltip))
        {
            _profilePopupPostId = post.Id;
            _openProfileRequested = true;
        }

        columns.Next();
        DrawBadges(post);
    }

    private void DrawCardPicture(RecruitmentPost post)
    {
        if (_isVenue)
        {
            ProfileAvatar.DrawInCard(_imageService, post.ImageUrl, CardPictureSize, null, false);
            return;
        }

        ProfileAvatar.DrawInCard(_imageService, post.ProfileImageUrl, CardPictureSize, post.BorderStyle, post.Booster);
    }

    private void DrawBadges(RecruitmentPost post)
    {
        using var list = UiList.Begin();
        if (post.Bank)
            UiBadge.Status(BankBadgeText, Tone.Success);

        UiBadge.Status(post.Nsfw, AudienceTone(post.Nsfw));
    }

    private void DrawCardActions(RecruitmentPost post)
    {
        if (!IsMine(post.Id))
        {
            using var columns = UiColumns.Begin("actions", [1f, 1f], 0f);
            DrawDetailsButton(post);
            columns.Next();
            DrawContactButton(post);
            return;
        }

        using var ownColumns = UiColumns.Begin("ownActions", [1f, 1f, 0f, 0f], 0f);
        DrawDetailsButton(post);
        ownColumns.Next();
        DrawContactButton(post);
        ownColumns.Next();
        DrawEditButton(post);
        ownColumns.Next();
        DrawDeleteButton(post);
    }

    private void DrawDetailsButton(RecruitmentPost post)
    {
        if (!UiButton.Draw("details", FontAwesomeIcon.InfoCircle, "Details", fill: true))
            return;

        _detailsId = post.Id;
        _openDetailsRequested = true;
    }

    private void DrawContactButton(RecruitmentPost post)
    {
        if (UiButton.Draw("contact", FontAwesomeIcon.CommentDots, "Contact", Variant.Secondary, fill: true))
            CopyTellToClipboard(post.PosterCharacter);
    }

    private void DrawEditButton(RecruitmentPost post)
    {
        if (UiIconButton.Draw("edit", FontAwesomeIcon.Pen, "Edit post"))
            BeginEdit(post);
    }

    private void DrawDeleteButton(RecruitmentPost post)
    {
        if (UiGuardedButton.DrawIcon("delete", FontAwesomeIcon.Trash, "Delete post", Variant.Danger))
            DeletePost(post.Id);
    }

    private bool IsMine(string postId)
    {
        var ownPosts = _config.RecruitmentPosts;
        for (var i = 0; i < ownPosts.Count; i++)
        {
            if (ownPosts[i].Id == postId && ownPosts[i].PostType == _postType)
                return true;
        }

        return false;
    }

    private void CopyTellToClipboard(string posterCharacter)
    {
        if (!TryBuildTellCommand(posterCharacter, out var command, out var target))
            return;

        ImGui.SetClipboardText(command);

        var msg = new SeStringBuilder()
            .AddText($"Copied \"/tell {target}\" to your clipboard. Paste it into chat to message them.")
            .Build();
        _chatGui.Print(msg, "Gamba Where");
    }

    private string TitleFor(RecruitmentPost post)
    {
        if (!_isVenue)
            return FormatNameWorld(post.PosterCharacter);

        return string.IsNullOrWhiteSpace(post.VenueName) ? "Venue" : post.VenueName;
    }

    private static int CountCardColumns()
    {
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var cardWidth = MinimumCardWidth * ImGuiHelpers.GlobalScale;
        var available = ImGui.GetContentRegionAvail().X;
        var count = (int)((available + gap) / (cardWidth + gap));
        return Math.Clamp(count, 1, CardWeights.Length);
    }

    private static void DrawCardDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return;

        var width = ImGui.GetContentRegionAvail().X;
        UiText.Draw(TextTruncate.ToLines(description, width, DescriptionLines));
    }

    private static void DrawCardGames(List<string> games)
    {
        if (games.Count == 0)
            return;

        var width = ImGui.GetContentRegionAvail().X;
        var shownCount = CountGamesThatFit(games, width);
        var shown = shownCount == games.Count ? games : games.GetRange(0, shownCount);
        GamePill.DrawList(shown, width);
    }

    private static int CountGamesThatFit(List<string> games, float width)
    {
        var gap = PillGap * ImGuiHelpers.GlobalScale;
        var usedWidth = GamePill.CalcSize(games[0]).X;

        for (var i = 1; i < games.Count; i++)
        {
            usedWidth += gap + GamePill.CalcSize(games[i]).X;
            if (usedWidth > width)
                return i;
        }

        return games.Count;
    }

    private static bool HasRecruitmentProfile(RecruitmentPost post) =>
        !string.IsNullOrWhiteSpace(post.ProfileImageUrl)
        || !string.IsNullOrWhiteSpace(post.Bio)
        || post.PreferredGames.Count > 0
        || post.Booster;

    private static CardEffectType GetCardEffect(RecruitmentPost post) =>
        CardEffectResolver.Resolve(post.CardEffectStyle, post.Booster);

    private static Tone AudienceTone(string audience) => audience switch
    {
        "NSFW" => Tone.Error,
        "Both" => Tone.Warning,
        _ => Tone.Accent,
    };

    private static bool TryBuildTellCommand(string posterCharacter, out string command, out string target)
    {
        command = string.Empty;
        target = string.Empty;

        if (string.IsNullOrWhiteSpace(posterCharacter))
            return false;

        var parts = posterCharacter.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return false;

        var world = parts[^1];
        var name = string.Join(' ', parts[..^1]);
        target = $"{name}@{world}";
        command = $"/tell {target} ";
        return true;
    }

    private static string FormatNameWorld(string posterCharacter)
    {
        var parts = posterCharacter.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $"{string.Join(' ', parts[..^1])}@{parts[^1]}" : posterCharacter;
    }
}
