using GambaWhere.Services;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public sealed class DiscordBotTab
{
    private const string BotInviteUrl = "https://discord.com/oauth2/authorize?client_id=1500574056154534078";

    private readonly ImageService _imageService;

    public DiscordBotTab(ImageService imageService)
    {
        _imageService = imageService;
    }

    public void Draw()
    {
        DrawInviteSection();

        using (var columns = UiColumns.Begin("setup", [1f, 1f]))
        {
            DrawSetupGuide();
            columns.Next();
            DiscordPreview.Draw(_imageService, true);
        }

        DrawBotCommands();
    }

    private void DrawInviteSection()
    {
        using var card = UiCard.Begin("invite", CardStyle.Panel, "Invite the bot");
        if (!card.Success)
            return;

        UiText.Draw(
            "Add the Gamba Where bot to your Discord server to post live gamba listings with your own nickname, "
                + "avatar, and optional dealer or venue filters. You need the Manage Server permission to invite it.");

        DiscordLink.Draw(
            _imageService,
            "Invite Bot",
            BotInviteUrl,
            "Open the bot invite in your browser:",
            "Copy the bot invite link to the clipboard.");
    }

    private static void DrawSetupGuide()
    {
        using var card = UiCard.Begin("guide", CardStyle.Panel, "Bot setup", stretch: true);
        if (!card.Success)
            return;

        UiNumberedStep.Draw(1, "Click Invite Bot above, choose your Discord server, and authorise the invite.");

        UiNumberedStep.Draw(
            2,
            "In the channel that should show listings, give the bot permission to Send Messages, Embed Links, "
                + "Attach Files, and Manage Webhooks.");

        UiNumberedStep.Draw(3, "In your server, run /gambawhere. Only Discord server administrators can use this command.");

        UiNumberedStep.Draw(
            4,
            "Choose Add Tracker, pick the channel from the list Discord shows, then enter a bot nickname "
                + "(for example Gamba Where | Your Venue) and optionally an avatar image URL.");

        UiNumberedStep.Draw(
            5,
            "Add at least your venue name under venue filters so only events for your venue appear on the tracker. "
                + "You can also add dealer filters as Name plus World (for example LARA CROFT TWINTANIA).");

        UiNumberedStep.Draw(
            6,
            "Choose Create Tracker. An idle No gamba banner is posted as a test and updates automatically when events go live.");

        UiNumberedStep.Draw(
            7,
            "Use Amend Tracker to change channel, nickname, image, or filters later, or Delete Tracker to remove it.");
    }

    private static void DrawBotCommands()
    {
        using var card = UiCard.Begin("commands", CardStyle.Panel, "Bot commands");
        if (!card.Success)
            return;

        UiText.Draw("Slash commands are used inside Discord. Management sessions time out after five minutes of inactivity.");
        UiKeyRow.Draw("/help", "Shows the command list and a short overview of what the bot does. Available to everyone.");
        UiKeyRow.Draw("/gambawhere", "Opens the management menu for this server. Restricted to server administrators.");

        UiDivider.Draw();
        UiText.Draw("Options in /gambawhere:", Tone.Muted);
        UiKeyRow.Draw("View Trackers", "Lists every tracker set up for this server, including nickname, image, and filters.");
        UiKeyRow.Draw("Add Tracker", "Select a channel from the list, then set nickname, optional avatar URL, and dealer or venue filters.");

        UiKeyRow.Draw(
            "Amend Tracker",
            "Edit Channel, Nickname, Image URL, or Filters on an existing tracker. Moving channel "
                + "reposts the idle banner and removes the old messages.");

        UiKeyRow.Draw("Delete Tracker", "Removes the tracker from the sheet and deletes the bot messages from that channel.");
    }
}
