using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Models;
using GambaWhere.Services;
using GambaWhere.UI.Components;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public class GameListTab
{
    private const string WarningMessage =
        "Third Party Software\n"
        + "These games are made by third party developers and are not reviewed or vetted by OOF Games. "
        + "Install and use them at your own risk. OOF Games accepts no responsibility for any harm or "
        + "damage caused by third party software.";
    private const string InstallDialogId = "installDialog";
    private const string DiscordLogo = "Icons/discordlogo.png";
    private const int SearchLength = 128;
    private const int CopiedMilliseconds = 2000;
    private const float PictureSize = 80f;
    private const float BadgeDrop = 5f;
    private const float FilterStackWidth = 480f;
    private const float FooterStackWidth = 440f;

    private readonly ImageService _imageService;
    private readonly GameStoreService _store;
    private readonly HashSet<string> _selectedCategories = new();
    private readonly HashSet<string> _selectedAuthors = new();
    private readonly Dictionary<int, string[]> _descriptions = new();

    private string _search = string.Empty;
    private GameStoreGame? _installGame;
    private bool _openInstallRequested;
    private long _copiedAtTick;
    private IReadOnlyList<GameStoreGame>? _preparedGames;
    private IReadOnlyList<string> _categoryOptions = [];
    private IReadOnlyList<string> _authorOptions = [];

    public GameListTab(ImageService imageService, GameStoreService store)
    {
        _imageService = imageService;
        _store = store;
    }

    public void OnSelected() => _store.RequestRefresh();

    public void Draw()
    {
        PrepareGames();

        UiNotice.Draw(WarningMessage, Tone.Warning);
        DrawFilters();
        DrawStatus();
        DrawGames();
        DrawInstallDialog();
    }

    private void PrepareGames()
    {
        var games = _store.Games;
        if (ReferenceEquals(games, _preparedGames))
            return;

        _preparedGames = games;
        _categoryOptions = CategoryOptions(games);
        _authorOptions = AuthorOptions(games);
        _descriptions.Clear();
        foreach (var game in games)
            _descriptions[game.Id] = SplitParagraphs(game.Description);
    }

    private void DrawFilters()
    {
        using var columns = UiColumns.Begin("filters", [2f, 1f, 1f], FilterStackWidth);
        UiTextField.Draw("search", "Search", ref _search, SearchLength, "Search games...");
        columns.Next();
        UiMultiCombo.Draw("category", "Category", _categoryOptions, _selectedCategories, tooltip: "Filter by category");
        columns.Next();
        UiMultiCombo.Draw("author", "Author", _authorOptions, _selectedAuthors, tooltip: "Filter by author");
    }

    private void DrawStatus()
    {
        if (_store.IsRefreshing || !_store.LastRefreshFailed)
            return;

        var updated = _store.LastUpdatedUtc;
        var message = updated != null
            ? $"Game store unreachable. Showing games saved {FormatAgo(updated.Value)}."
            : "Game store unreachable.";
        UiNotice.Draw(message, Tone.Warning);
    }

    private void DrawGames()
    {
        var games = _store.Games;
        if (games.Count == 0)
        {
            DrawNoGames();
            return;
        }

        var hasMatch = false;
        foreach (var game in games)
        {
            if (!Matches(game))
                continue;

            hasMatch = true;
            DrawGame(game);
        }

        if (!hasMatch)
            UiEmptyState.Draw(FontAwesomeIcon.Search, "No games found", "No games match your search.");
    }

    private void DrawNoGames()
    {
        if (_store.IsRefreshing)
        {
            UiEmptyState.Draw(FontAwesomeIcon.HourglassHalf, "Loading games...", "");
            return;
        }

        if (_store.LastUpdatedUtc != null && !_store.LastRefreshFailed)
        {
            UiEmptyState.Draw(FontAwesomeIcon.Store, "No games yet", "The game store has no games listed yet.");
            return;
        }

        UiEmptyState.Draw(FontAwesomeIcon.Store, "No games to show", "The game store is unreachable and no games have been saved yet.");
    }

    private bool Matches(GameStoreGame game)
    {
        if (_selectedCategories.Count > 0 && !_selectedCategories.Contains(game.GameType))
            return false;

        if (_selectedAuthors.Count > 0 && !SplitAuthors(game.Authors).Any(_selectedAuthors.Contains))
            return false;

        if (string.IsNullOrWhiteSpace(_search))
            return true;

        var term = _search.Trim();
        return ContainsTerm(game.Name, term)
            || ContainsTerm(game.GameType, term)
            || ContainsTerm(game.Authors, term)
            || ContainsTerm(game.Description, term)
            || ContainsTerm(game.DeveloperName, term);
    }

    private void DrawGame(GameStoreGame game)
    {
        using var id = ImRaii.PushId(game.Id);
        using var card = UiCard.Begin("game", CardStyle.Panel);
        if (!card.Success)
            return;

        using (var columns = UiColumns.Begin("details", [0f, 1f], 0f))
        {
            DrawPicture(game.ImageUrl);
            columns.Next();
            DrawHeading(game);
            DrawDescription(game);
        }

        DrawFooter(game);
    }

    private void DrawPicture(string? imageUrl)
    {
        var picture = string.IsNullOrWhiteSpace(imageUrl) ? null : _imageService.GetFromUrlTrimmed(imageUrl);
        if (picture == null || picture.Width <= 0 || picture.Height <= 0)
        {
            UiCircleImage.Draw(null, PictureSize);
            return;
        }

        var longestSide = MathF.Max(picture.Width, picture.Height);
        var size = new Vector2(picture.Width, picture.Height) * (PictureSize / longestSide);
        var box = new Vector2(PictureSize);
        var offset = (box - size) * (0.5f * ImGuiHelpers.GlobalScale);

        using var group = ImRaii.Group();
        var start = ImGui.GetCursorPos();
        ImGuiHelpers.ScaledDummy(box);
        ImGui.SetCursorPos(start + offset);
        UiImage.Draw(picture, size);
    }

    private void DrawDescription(GameStoreGame game)
    {
        if (!_descriptions.TryGetValue(game.Id, out var paragraphs) || paragraphs.Length == 0)
            return;

        using var list = UiList.Begin();
        foreach (var paragraph in paragraphs)
            UiText.Draw(paragraph);
    }

    private void DrawFooter(GameStoreGame game)
    {
        using var columns = UiColumns.Begin("footer", [1f, 0f], FooterStackWidth);
        DrawPlayerBadge(game);
        columns.Next();
        DrawButtons(game);
    }

    private void DrawButtons(GameStoreGame game)
    {
        var hasInstall = !string.IsNullOrWhiteSpace(game.RepoUrl);
        var hasInfo = !string.IsNullOrWhiteSpace(game.InfoUrl);
        var hasDiscord = !string.IsNullOrWhiteSpace(game.DiscordInviteUrl);

        if (hasInstall)
            DrawInstallButton(game);

        if (hasInstall && hasInfo)
            ImGui.SameLine();

        if (hasInfo)
            DrawInfoButton(game.InfoUrl!);

        if (hasDiscord && (hasInstall || hasInfo))
            ImGui.SameLine();

        if (hasDiscord)
            DrawDiscordButton(game.DiscordInviteUrl!);
    }

    private void DrawInstallButton(GameStoreGame game)
    {
        if (!UiButton.Draw("install", FontAwesomeIcon.Download, "Install", tooltip: "How to install"))
            return;

        _installGame = game;
        _openInstallRequested = true;
    }

    private void DrawDiscordButton(string inviteUrl)
    {
        var logo = _imageService.GetBundledTexture(DiscordLogo);
        if (UiButton.Draw("discord", logo, "Discord", Variant.Secondary, tooltip: $"Join the Discord\n{inviteUrl}"))
            OpenBrowser.TryOpen(inviteUrl);
    }

    private void DrawInstallDialog()
    {
        if (_installGame == null)
            return;

        if (_openInstallRequested)
        {
            UiDialog.Open(InstallDialogId);
            _openInstallRequested = false;
        }

        using var dialog = UiDialog.Begin(InstallDialogId, $"Install {_installGame.Name}", closeLabel: "Close");
        if (!dialog.Success)
        {
            _installGame = null;
            return;
        }

        UiNumberedStep.Draw(1, "Type /xlsettings in the in-game chat.");
        UiNumberedStep.Draw(2, "Navigate to the Experimental tab.");
        UiNumberedStep.Draw(3, "Paste the following link into the Custom Plugin Repositories section:");
        DrawRepositoryLink(_installGame.RepoUrl!);
        UiNumberedStep.Draw(4, "Click the + button, ensure the repository is Enabled, and click Save and Close.");
        UiNumberedStep.Draw(5, $"Type /xlplugins, search for \"{_installGame.Name}\", and click Install.");
    }

    private void DrawRepositoryLink(string url)
    {
        using var columns = UiColumns.Begin("repositoryLink", [1f, 0f], 0f);
        UiNotice.Draw(url, Tone.Accent);

        columns.Next();
        var isCopied = Environment.TickCount64 - _copiedAtTick < CopiedMilliseconds;
        var icon = isCopied ? FontAwesomeIcon.Check : FontAwesomeIcon.Copy;
        var label = isCopied ? "Copied" : "Copy Link";
        var width = UiButton.MeasureWidth(FontAwesomeIcon.Copy, "Copy Link", ButtonSize.Normal);
        if (!UiButton.Draw("copy", icon, label, minimumWidth: width))
            return;

        ImGui.SetClipboardText(url);
        _copiedAtTick = Environment.TickCount64;
    }

    private static void DrawHeading(GameStoreGame game)
    {
        using var columns = UiColumns.Begin("heading", [1f, 0f], 0f);
        using (UiList.Begin())
        {
            UiText.DrawFitted(game.Name, Tone.Accent, TextSize.Heading);
            UiText.Draw($"by {game.Authors}", Tone.Muted, TextSize.Small);
        }

        columns.Next();
        if (!string.IsNullOrWhiteSpace(game.GameType))
            GamePill.Draw(game.GameType);
    }

    private static void DrawPlayerBadge(GameStoreGame game)
    {
        var label = PlayerCountLabel(game);
        if (label == null)
            return;

        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + (BadgeDrop * ImGuiHelpers.GlobalScale));
        UiBadge.Count(label);
    }

    private static void DrawInfoButton(string url)
    {
        if (UiButton.Draw("info", FontAwesomeIcon.InfoCircle, "Info", Variant.Secondary, tooltip: $"More information\n{url}"))
            OpenBrowser.TryOpen(url);
    }

    private static string? PlayerCountLabel(GameStoreGame game)
    {
        if (game.PlayersOver24)
            return "24+ players";
        if (game.MaxPlayers is > 0)
            return $"Up to {game.MaxPlayers} players";
        return null;
    }

    private static IReadOnlyList<string> CategoryOptions(IReadOnlyList<GameStoreGame> games) =>
        games
            .Select(g => g.GameType)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static IReadOnlyList<string> AuthorOptions(IReadOnlyList<GameStoreGame> games) =>
        games
            .SelectMany(g => SplitAuthors(g.Authors))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string[] SplitParagraphs(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return [];

        return description.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string[] SplitAuthors(string authors) =>
        authors.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool ContainsTerm(string? text, string term) =>
        !string.IsNullOrEmpty(text) && text.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string FormatAgo(DateTime utc)
    {
        var span = DateTime.UtcNow - utc;
        if (span < TimeSpan.FromMinutes(1))
            return "just now";
        if (span < TimeSpan.FromHours(1))
            return $"{(int)span.TotalMinutes} min ago";
        if (span < TimeSpan.FromHours(48))
            return $"{(int)span.TotalHours} hr ago";
        return $"{(int)span.TotalDays} days ago";
    }
}
