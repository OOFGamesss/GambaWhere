using System.Numerics;
using Dalamud.Interface;
using GambaWhere.Services;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public class SupportTab
{
    private const string OofGamesDiscordUrl = "https://discord.gg/vM6ff4h5Ym";
    private const string OofGamesWebsiteUrl = "https://oofgames.fyi";
    private const float CreatorStackWidth = 560f;
    private const float LinksStackWidth = 400f;

    private static readonly Vector2 LogoSize = new(186f, 186f);

    private readonly ImageService _imageService;

    public SupportTab(ImageService imageService)
    {
        _imageService = imageService;
    }

    public void Draw()
    {
        DrawCreator();
        DrawFaq();
    }

    private void DrawCreator()
    {
        using var card = UiCard.Begin("creator", CardStyle.Panel, "Created by OOF Games");
        if (!card.Success)
            return;

        using var columns = UiColumns.Begin("creatorColumns", [0f, 1f], CreatorStackWidth);
        UiImage.Draw(_imageService.GetBundledTexture("Icons/oofgames.png"), LogoSize);

        columns.Next();
        UiText.Draw("PLAY HARD, WIN BIG", Tone.Primary, TextSize.Heading);
        UiText.Draw("Gamba Where is an OOF Games experience. Get support, updates, and community resources below.");
        DrawLinks();
        UiText.Draw("Join the OOF Games Discord, or visit the OOF Games website.", Tone.Muted, TextSize.Small);
    }

    private void DrawLinks()
    {
        var discordLogo = _imageService.GetBundledTexture("Icons/discordlogo.png");

        using var columns = UiColumns.Begin("links", [1f, 1f], LinksStackWidth);
        if (UiButton.Draw("discord", discordLogo, "Join the Discord", Variant.Primary, ButtonSize.Large, true, LinkTooltip(OofGamesDiscordUrl)))
            OpenBrowser.TryOpen(OofGamesDiscordUrl);

        columns.Next();
        if (UiButton.Draw("website", FontAwesomeIcon.Globe, "OOF Games Website", Variant.Secondary, ButtonSize.Large, true, LinkTooltip(OofGamesWebsiteUrl)))
            OpenBrowser.TryOpen(OofGamesWebsiteUrl);
    }

    private static void DrawFaq()
    {
        using var card = UiCard.Begin("faq", CardStyle.Panel, "Frequently Asked Questions");
        if (!card.Success)
            return;

        using var list = UiList.Begin();

        DrawQuestion(
            "venue",
            "How do I add a venue?",
            "Open Guide → Add Venue for the Join Discord button and the full guide. Submissions are handled in #add_venue under the Support category.");

        DrawQuestion(
            "discordBot",
            "Is there a Discord bot for this?",
            "Yes. Open Guide → Gamba Where Bot for the invite link, setup guide, and command reference. You can brand the tracker with your venue image and nickname, and filter events by dealer or venue name.");

        DrawQuestion(
            "nearby",
            "Why did a window open, and what is on the floor?",
            "Somebody near you is hosting a game you can join, such as Spin the Bottle, and the bottle belongs to it. Only players with Gamba Where can see it. You can turn off the window, the props or both under Settings → UI → Nearby Games.");

        DrawQuestion(
            "privacy",
            "What is sent when I join a nearby game?",
            "Your name, only when you press Join, and your location, only when there is a game where you are. Both are scrambled on your PC first, so the server never gets a readable one.");

        DrawQuestion(
            "bug",
            "How do I report a bug?",
            "Post in #report_bugs with a clear description of what you were doing when the problem occurred. Screenshots help us reproduce and fix issues.");

        DrawQuestion(
            "feature",
            "How do I request a feature?",
            "Use #request_features and explain what you would like added, plus any context that helps us understand the request.");

        DrawQuestion(
            "software",
            "Can I request a plugin, Discord bot or website?",
            "For a similar plugin, a Discord bot, another plugin type or a website, post in #request_software and we will see what we can do.");
    }

    private static void DrawQuestion(string id, string question, string answer)
    {
        using var entry = UiDisclosure.Begin(id, question);
        if (entry.Success)
            UiText.Draw(answer, Tone.Secondary, TextSize.Small);
    }

    private static string LinkTooltip(string url) => $"Open in browser:\n{url}";
}
