using GambaWhere.Services;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Layout;

namespace GambaWhere.UI.Tabs;

public sealed class AddVenueTab
{
    private const string OofGamesDiscordUrl = "https://discord.gg/vM6ff4h5Ym";

    private readonly ImageService _imageService;

    public AddVenueTab(ImageService imageService)
    {
        _imageService = imageService;
    }

    public void Draw()
    {
        using (var columns = UiColumns.Begin("discord", [1f, 1f]))
        {
            DrawJoinSection();
            columns.Next();
            DrawVenueButtons();
        }

        DrawSetupGuide();
    }

    private void DrawJoinSection()
    {
        using var card = UiCard.Begin("join", CardStyle.Panel, "Join Discord", stretch: true);
        if (!card.Success)
            return;

        UiText.Draw(
            "Venue submissions are handled in the OOF Games Discord. Join the server, then open #add_venue "
                + "under the Support category to add, edit, or delete venues on Gamba Where.");

        using var footer = card.BeginFooter();
        DiscordLink.Draw(
            _imageService,
            "Join Discord",
            OofGamesDiscordUrl,
            "Open the OOF Games Discord in your browser:",
            "Copy the Discord invite link to the clipboard.");
    }

    private static void DrawVenueButtons()
    {
        using var card = UiCard.Begin("buttons", CardStyle.Panel, "Discord buttons", stretch: true);
        if (!card.Success)
            return;

        UiText.Draw("The buttons are on the guide post in #add_venue. Only you can see the replies.");
        UiKeyRow.Draw("View My Venues", "Lists the venues you have submitted and whether they are approved.");
        UiKeyRow.Draw("Add New Venue", "Submits a new venue.");
        UiKeyRow.Draw("Edit Venue", "Changes a venue you have submitted.");
        UiKeyRow.Draw("Delete Venue", "Removes a venue you have submitted.");
    }

    private static void DrawSetupGuide()
    {
        using var card = UiCard.Begin("guide", CardStyle.Panel, "Adding Venue Guide");
        if (!card.Success)
            return;

        UiNumberedStep.Draw(1, "In Discord, open #add_venue under the Support category.");
        UiNumberedStep.Draw(2, "Press View My Venues on the guide post to see venues you have submitted.");
        UiNumberedStep.Draw(3, "Press Add New Venue to submit a venue, then pick how to enter the details:");
        UiKeyRow.Draw("Partake URL", "Use this if you have a Partake link for the venue.");
        UiKeyRow.Draw("Manual", "Use this if you have the venue name, Discord URL (optional), and image at hand.");
        UiNumberedStep.Draw(4, "Press Edit Venue to change one you already submitted. Partake venues copy the latest details from Partake, and manual ones let you type the changes.");
        UiNumberedStep.Draw(5, "Press Delete Venue to remove any venues you have submitted that you no longer want on Gamba Where.");
    }
}
