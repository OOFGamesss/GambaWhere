using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.Services;
using GambaWhere.UI.CardEffects;
using GambaWhere.UI.Components;
using GambaWhere.Utility;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class ProfilesTab
{
    private const int MaxBioLines = 5;
    private const int CardBioLines = 2;
    private const float CardAvatarSize = 80f;
    private const float MinimumCardWidth = 340f;

    private static readonly string[] DecorationLabels = ["None", "[Beta] Gamba Where", "[Booster] Galaxy", "[Booster] Hearts", "[Booster] Holographic", "Christmas", "Halloween", "High Roller"];
    private static readonly string[] DecorationValues = ["none", "gwbeta", "galaxy", "hearts", "booster", "christmas", "halloween", "highroller"];
    private static readonly string[] BoosterLockedValues = ["booster", "hearts", "galaxy"];
    private static readonly float[] CardWeights = [1f, 1f, 1f, 1f];

    private readonly Configuration _config;
    private readonly ImageService _imageService;
    private readonly PlayerInfoService _playerInfo;
    private readonly FileDialogManager _fileDialog = new();
    private readonly ProfileImageCropper _cropper = new();
    private readonly HashSet<string> _draftGames = new();
    private readonly ProfilePopup.Data _preview = new();

    private GambaProfile? _draft;
    private bool _isNew;
    private string? _pendingOriginalSource;
    private string? _pendingPreviewPath;
    private float _pendingZoom = 1f;
    private float _pendingCenterX = 0.5f;
    private float _pendingCenterY = 0.5f;
    private string? _pendingImageError;
    private string? _editError;
    private string? _pendingBrowsePath;
    private GambaProfile? _pendingDeletion;

    public ProfilesTab(Configuration config, ImageService imageService, PlayerInfoService playerInfo)
    {
        _config = config;
        _imageService = imageService;
        _playerInfo = playerInfo;
    }

    private static string[] PreferredGameOptions => GambaEventsTab.KnownGameTypes;

    public void Draw()
    {
        DrawFileDialog();

        if (_pendingBrowsePath != null)
        {
            ApplyPickedImage(_pendingBrowsePath);
            _pendingBrowsePath = null;
        }

        if (_cropper.Draw(_imageService, out var crop))
            ApplyCrop(crop);

        if (_draft != null)
            DrawEditor(_draft);
        else
            DrawList();
    }

    private void DrawFileDialog()
    {
        using var colours = ImRaii.DefaultColors();
        using var style = ImRaii.DefaultStyle();
        _fileDialog.Draw();
    }

    private void DrawList()
    {
        if (UiButton.Draw("newProfile", FontAwesomeIcon.Plus, "New Profile", Variant.Success))
            BeginCreate();

        if (_config.Profiles.Count == 0)
        {
            UiEmptyState.Draw(FontAwesomeIcon.IdBadge, "No profiles yet", "Create one to attach your picture, bio, and preferred games to your events.");
            return;
        }

        DrawProfileCards();
        DeletePendingProfile();
    }

    private void DrawProfileCards()
    {
        var profiles = _config.Profiles;
        var columnCount = CountCardColumns();
        var weights = CardWeights.AsSpan(0, columnCount);

        for (var first = 0; first < profiles.Count; first += columnCount)
        {
            using var id = ImRaii.PushId(first);
            using var columns = UiColumns.Begin("profiles", weights, 0f);
            var end = Math.Min(first + columnCount, profiles.Count);
            for (var i = first; i < end; i++)
            {
                if (i > first)
                    columns.Next();

                DrawProfileCard(profiles[i]);
            }
        }
    }

    private void DrawProfileCard(GambaProfile profile)
    {
        using var id = ImRaii.PushId(profile.Id);

        var effect = CardEffectResolver.Resolve(profile.CardEffectStyle, profile.Booster);
        using var card = EffectCard.Begin("card", effect, profile.Name, _imageService, stretch: true);
        if (!card.Success)
            return;

        DrawCardHeading(profile);
        DrawCardBio(profile.Bio);
        DrawCardGames(profile.PreferredGames);

        using var footer = card.BeginFooter();
        DrawCardButtons(profile);
    }

    private void DrawCardHeading(GambaProfile profile)
    {
        var path = _imageService.GetProfileImagePath(profile.ImageFileName);
        var picture = path != null ? _imageService.GetFromPath(path) : null;
        var name = string.IsNullOrWhiteSpace(profile.Name) ? "(unnamed)" : profile.Name;

        using var columns = UiColumns.Begin("heading", [1f, 0f], 0f);
        ProfileAvatar.DrawInCard(_imageService, picture, CardAvatarSize, profile.BorderStyle, profile.Booster);
        CardHeading.DrawBesidePicture(name, "");

        columns.Next();
        if (profile.Booster)
            UiBadge.Status("Booster", Tone.Highlight);
    }

    private void DrawCardButtons(GambaProfile profile)
    {
        if (UiIconButton.Draw("edit", FontAwesomeIcon.Pen, "Edit"))
            BeginEdit(profile);

        ImGui.SameLine();
        if (UiGuardedButton.DrawIcon("delete", FontAwesomeIcon.TrashAlt, "Delete", Variant.Danger))
            _pendingDeletion = profile;
    }

    private void DeletePendingProfile()
    {
        if (_pendingDeletion == null)
            return;

        DeleteProfile(_pendingDeletion);
        _pendingDeletion = null;
    }

    private bool HasPicture(GambaProfile draft) =>
        _pendingPreviewPath != null || !string.IsNullOrWhiteSpace(draft.ImageFileName);

    private bool CanSaveDraft() =>
        _draft != null
        && !string.IsNullOrWhiteSpace(_draft.Name)
        && HasPicture(_draft)
        && _pendingImageError == null;

    private bool CanReCrop(GambaProfile draft) => CropSourcePath(draft) != null;

    private string? CropSourcePath(GambaProfile draft)
    {
        if (_pendingOriginalSource != null)
            return _pendingOriginalSource;

        return _imageService.GetProfileImagePath(draft.OriginalImageFileName)
            ?? _imageService.GetProfileImagePath(draft.ImageFileName);
    }

    private void BeginCreate()
    {
        _draft = new GambaProfile();
        _isNew = true;
        _draftGames.Clear();
        ResetPendingPicture();
        _editError = null;
        RefreshPreviewGames();
    }

    private void BeginEdit(GambaProfile profile)
    {
        _draft = Clone(profile);
        _isNew = false;
        _draftGames.Clear();
        foreach (var g in profile.PreferredGames)
            _draftGames.Add(g);
        ResetPendingPicture();
        _editError = null;
        RefreshPreviewGames();
    }

    private void CancelEdit()
    {
        _draft = null;
        ResetPendingPicture();
        _editError = null;
    }

    private void ResetPendingPicture()
    {
        _imageService.DeleteTemp(_pendingPreviewPath);
        _pendingPreviewPath = null;
        _pendingOriginalSource = null;
        _pendingZoom = 1f;
        _pendingCenterX = 0.5f;
        _pendingCenterY = 0.5f;
        _pendingImageError = null;
    }

    private void OpenPicturePicker()
    {
        _fileDialog.OpenFileDialog(
            "Select Profile Picture",
            "Image Files{.png,.jpg,.jpeg}",
            (success, paths) =>
            {
                if (success && paths.Count > 0)
                    _pendingBrowsePath = paths[0];
            },
            1);
    }

    private void ApplyPickedImage(string sourcePath)
    {
        _editError = null;

        if (!_imageService.ValidateProfileSource(sourcePath, out var error))
        {
            _pendingImageError = error;
            return;
        }

        _pendingImageError = null;
        _cropper.Open(sourcePath, 1f, 0.5f, 0.5f);
    }

    private void OpenCropEditor(GambaProfile draft)
    {
        var source = CropSourcePath(draft);
        if (source == null)
            return;

        var fromPending = _pendingOriginalSource != null;
        var zoom = fromPending ? _pendingZoom : draft.ImageCropZoom;
        var centerX = fromPending ? _pendingCenterX : draft.ImageCropCenterX;
        var centerY = fromPending ? _pendingCenterY : draft.ImageCropCenterY;
        _cropper.Open(source, zoom, centerX, centerY);
    }

    private void ApplyCrop(ProfileImageCropper.CropSelection crop)
    {
        var preview = _imageService.CreateCropPreview(crop.SourcePath, crop.Zoom, crop.CenterX, crop.CenterY, out var error);
        if (preview == null)
        {
            _pendingImageError = error ?? "Could not process that picture.";
            return;
        }

        _imageService.DeleteTemp(_pendingPreviewPath);
        _pendingPreviewPath = preview;
        _pendingOriginalSource = crop.SourcePath;
        _pendingZoom = crop.Zoom;
        _pendingCenterX = crop.CenterX;
        _pendingCenterY = crop.CenterY;
        _pendingImageError = null;
    }

    private void SaveDraft()
    {
        var draft = _draft!;
        draft.Name = draft.Name.Trim();

        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            _editError = "Profile name is required.";
            return;
        }

        if (draft.Bio.Length > GambaProfile.BioMaxLength)
        {
            _editError = $"Bio must be {GambaProfile.BioMaxLength} characters or fewer.";
            return;
        }

        if (UserTextGuard.ContainsDisallowedContent(draft.Bio))
        {
            _editError = "Bio must not contain URLs or HTML.";
            return;
        }

        if (_pendingPreviewPath == null && string.IsNullOrWhiteSpace(draft.ImageFileName))
        {
            _editError = "A picture is required.";
            return;
        }

        if (_pendingPreviewPath != null && !CommitPicture(draft))
            return;

        draft.PreferredGames = PreferredGameOptions.Where(_draftGames.Contains).ToList();
        draft.Bio = draft.Bio.Trim();

        CommitDraft(draft);
        CancelEdit();
    }

    private bool CommitPicture(GambaProfile draft)
    {
        var ok = _imageService.SaveProfileImageSet(
            _pendingOriginalSource!, draft.Id, _pendingZoom, _pendingCenterX, _pendingCenterY,
            out var originalName, out var squareName, out var error);
        if (!ok)
        {
            _editError = error ?? "Could not save that picture.";
            return false;
        }

        draft.ImageFileName = squareName;
        draft.OriginalImageFileName = originalName;
        draft.ImageCropZoom = _pendingZoom;
        draft.ImageCropCenterX = _pendingCenterX;
        draft.ImageCropCenterY = _pendingCenterY;
        _imageService.ReloadImages();

        draft.UploadedImageUrl = null;
        draft.UploadedImageHash = null;
        return true;
    }

    private void CommitDraft(GambaProfile draft)
    {
        if (_isNew)
        {
            _config.Profiles.Add(draft);
        }
        else
        {
            var index = _config.Profiles.FindIndex(p => p.Id == draft.Id);
            if (index >= 0)
                _config.Profiles[index] = draft;
            else
                _config.Profiles.Add(draft);
        }

        _config.Save();
    }

    private void DeleteProfile(GambaProfile profile)
    {
        _imageService.DeleteProfileImage(profile.ImageFileName);
        _imageService.DeleteProfileImage(profile.OriginalImageFileName);
        _imageService.ReloadImages();

        _config.Profiles.RemoveAll(p => p.Id == profile.Id);
        if (_config.SelectedProfileId == profile.Id)
            _config.SelectedProfileId = null;

        _config.Save();
    }

    private static int CountCardColumns()
    {
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var cardWidth = MinimumCardWidth * ImGuiHelpers.GlobalScale;
        var available = ImGui.GetContentRegionAvail().X;
        var count = (int)((available + gap) / (cardWidth + gap));
        return Math.Clamp(count, 1, CardWeights.Length);
    }

    private static void DrawCardBio(string bio)
    {
        UiText.Draw("Bio", Tone.Muted, TextSize.Small);
        if (string.IsNullOrWhiteSpace(bio))
        {
            UiText.Draw("No bio.", Tone.Disabled);
            return;
        }

        var width = ImGui.GetContentRegionAvail().X;
        UiText.Draw(TextTruncate.ToLines(bio, width, CardBioLines));
    }

    private static void DrawCardGames(List<string> games)
    {
        UiText.Draw("Preferred Games", Tone.Muted, TextSize.Small);
        if (games.Count == 0)
        {
            UiText.Draw("None listed.", Tone.Disabled);
            return;
        }

        GamePill.DrawList(games, ImGui.GetContentRegionAvail().X);
    }

    private static GambaProfile Clone(GambaProfile source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        ImageFileName = source.ImageFileName,
        OriginalImageFileName = source.OriginalImageFileName,
        ImageCropZoom = source.ImageCropZoom,
        ImageCropCenterX = source.ImageCropCenterX,
        ImageCropCenterY = source.ImageCropCenterY,
        Bio = source.Bio,
        PreferredGames = new List<string>(source.PreferredGames),
        Booster = source.Booster,
        BorderStyle = source.BorderStyle,
        CardEffectStyle = source.CardEffectStyle,
        UploadedImageUrl = source.UploadedImageUrl,
        UploadedImageHash = source.UploadedImageHash
    };
}
