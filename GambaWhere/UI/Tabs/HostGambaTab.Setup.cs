using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class HostGambaTab
{
    private const string NoProfile = "None";
    private const float ProfilePictureSize = 56f;
    private const float FieldStackWidth = 300f;

    private void DrawSetupCard()
    {
        using var card = UiCard.Begin("setup", CardStyle.Panel, "Setup", stretch: true);
        if (!card.Success)
            return;

        DrawProfileRow();

        using var fields = UiColumns.Begin("venueAndGame", [1f, 1f], FieldStackWidth);
        DrawVenueField();
        fields.Next();
        DrawGameField();
    }

    private void DrawProfileRow()
    {
        var selected = GetSelectedProfile();

        using (var columns = UiColumns.Begin("profile", [0f, 1f], 0f))
        {
            DrawProfilePicture(selected);
            columns.Next();
            DrawProfileField(selected);
        }

        if (_config.Profiles.Count == 0)
            UiText.Draw("Create one on the Profiles tab.", Tone.Muted, TextSize.Small);
    }

    private void DrawProfilePicture(GambaProfile? profile)
    {
        var path = profile != null ? _imageService.GetProfileImagePath(profile.ImageFileName) : null;
        var picture = path != null ? _imageService.GetFromPath(path) : null;
        UiCircleImage.Draw(picture, ProfilePictureSize);
    }

    private void DrawProfileField(GambaProfile? selected)
    {
        using var combo = UiCombo.Begin("profilePicker", "Profile", selected?.Name ?? NoProfile);
        if (!combo.Success)
            return;

        if (combo.Option(NoProfile, selected == null) && selected != null)
            SelectProfile(null);

        foreach (var profile in _config.Profiles)
        {
            using var id = ImRaii.PushId(profile.Id);
            var isSelected = profile.Id == _config.SelectedProfileId;
            if (combo.Option(profile.Name, isSelected) && !isSelected)
                SelectProfile(profile.Id);
        }
    }

    private void SelectProfile(string? profileId)
    {
        _config.SelectedProfileId = profileId;
        _config.Save();
    }

    private void DrawVenueField()
    {
        var venueName = _form.SelectedVenueName;
        if (VenueSearchCombo.Draw("venuePicker", "Venue", ref venueName, _config.FavouriteVenues, _config.Save))
            _form.SelectedVenueName = venueName;
    }

    private void DrawGameField()
    {
        using var combo = UiCombo.Begin("gamePicker", "Game", GameTypes[_form.SelectedGameIndex]);
        if (!combo.Success)
            return;

        for (var i = 0; i < GameTypes.Length; i++)
        {
            var isSelected = i == _form.SelectedGameIndex;
            if (!combo.Option(GameTypes[i], isSelected) || isSelected)
                continue;

            _form.SelectedGameIndex = i;
            OnGameTypeChanged();
        }
    }

    private void OnGameTypeChanged()
    {
        _form.RuleConfig = _ruleConfigs[_form.SelectedGameIndex];
        _selectedGameKey = GetSelectedGameType();
        _form.SelectedPresetIndex = 0;
        _form.SelectedRuleSourceIndex = 0;
        LoadSelectedPreset();
        _showAddPresetInput = false;
        _showRenamePresetInput = false;
    }

    private GambaProfile? GetSelectedProfile()
    {
        foreach (var profile in _config.Profiles)
        {
            if (profile.Id == _config.SelectedProfileId)
                return profile;
        }

        return null;
    }
}
