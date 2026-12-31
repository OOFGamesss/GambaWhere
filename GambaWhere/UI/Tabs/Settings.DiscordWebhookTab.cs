using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Plugin.Services;
using GambaWhere.Config;
using GambaWhere.Discord;
using GambaWhere.Services;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public sealed class DiscordWebhookTab
{
    private const int UrlBufferLength = 1536;
    private const int PathBufferLength = 1024;
    private const float BannerPreviewWidth = 320f;

    private const string VenueServiceMessage =
        "OOF Games offers this as a venue service where it can be branded as your own gamba tracker "
            + "with filters on only allowing certain gamba hosts names and venue names.\n"
            + "Contact me on Discord for more information.";

    private const string EnableTooltip =
        "New rows start disabled: paste the webhook URL, then enable when ready. "
            + "Enable must stay on for this URL to receive idle and session embeds.";

    private const string RetryTooltip =
        "Delivery failed recently: turn Enable off and on again to retry the webhook (PATCH, or POST "
            + "if the Discord message was removed). Tick Enable whenever you want this URL to receive idle "
            + "and session embeds.";

    private readonly Configuration _config;
    private readonly WebhookService _discordWebhook;
    private readonly ImageService _imageService;
    private readonly IPluginLog _log;
    private readonly List<string> _lastCommittedUrls = new();
    private readonly List<string> _urlDrafts = new();
    private readonly FileDialogManager _fileDialog = new();
    private readonly Dictionary<string, string> _pendingBrowse = new();

    private int? _pendingRowRemovalIndex;
    private string _idlePathDraft = string.Empty;
    private string _activePathDraft = string.Empty;
    private string? _idleApplyError;
    private string? _activeApplyError;

    public DiscordWebhookTab(
        Configuration config,
        WebhookService discordWebhook,
        ImageService imageService,
        IPluginLog log)
    {
        _config = config;
        _discordWebhook = discordWebhook;
        _imageService = imageService;
        _log = log;
    }

    public void Draw()
    {
        DrawFileDialog();
        EnsureDiscordRowsPresent();
        FlushPendingRowRemoval();

        if (WebhookService.TabShouldWarn(_config))
        {
            UiNotice.Draw(
                "One or more webhooks failed to deliver. The row stays marked as failed until a send succeeds "
                    + "again. Turn Enable off then on on that row to retry (PATCH, then POST if the message no longer exists). "
                    + "Check that the webhook URL still works in Discord.",
                Tone.Error);
        }

        using (var columns = UiColumns.Begin("introduction", [1f, 1f]))
        {
            DrawSetupGuide();
            columns.Next();
            DiscordPreview.Draw(_imageService, true);
        }

        DrawWebhooks();
        DrawCustomBanners();
        UiNotice.Draw(VenueServiceMessage);
    }

    private void DrawFileDialog()
    {
        using var colours = ImRaii.DefaultColors();
        using var style = ImRaii.DefaultStyle();
        _fileDialog.Draw();
    }

    private void DrawWebhooks()
    {
        DiscordWebhookEntry[] snapshot;
        lock (_config)
        {
            GrowCommittedSnapshotsLocked(_config.DiscordWebhooks);
            snapshot = [.. _config.DiscordWebhooks];
        }

        using var card = UiCard.Begin("webhooks", CardStyle.Panel, "Webhook API URLs");
        if (!card.Success)
            return;

        for (var i = 0; i < snapshot.Length; i++)
            DrawWebhookRow(snapshot[i], i, snapshot.Length);
    }

    private void DrawWebhookRow(DiscordWebhookEntry entry, int index, int rowCount)
    {
        using var id = ImRaii.PushId(index);

        if (index > 0)
            UiDivider.Draw();

        using (var columns = UiColumns.Begin("row", [1f, 0f], 0f))
        {
            DrawUrlField(entry, index);
            columns.NextBelowLabel();
            DrawRowButtons(index, rowCount);
        }

        DrawEnabled(entry, index);
        if (!entry.PostFailed)
            return;

        ImGui.SameLine();
        UiBadge.Status("Delivery failed", Tone.Error);
    }

    private void DrawUrlField(DiscordWebhookEntry entry, int index)
    {
        var url = _urlDrafts[index];
        UiTextField.Draw("url", "Webhook URL", ref url, UrlBufferLength);

        _urlDrafts[index] = url;
        EvaluateUrlCommitted(entry, index);
    }

    private void DrawEnabled(DiscordWebhookEntry entry, int index)
    {
        var isEnabled = entry.Enabled;
        var tooltip = entry.PostFailed ? RetryTooltip : EnableTooltip;
        if (UiCheckbox.Draw("enabled", "Enable", ref isEnabled, tooltip))
            ToggleEnabled(entry, isEnabled, index);
    }

    private void DrawRowButtons(int index, int rowCount)
    {
        if (UiIconButton.Draw("add", FontAwesomeIcon.Plus, "Add a webhook row below this one."))
            InsertBlankBelow(index);

        ImGui.SameLine();

        var canRemove = rowCount > 1;
        var tooltip = canRemove ? "Remove this webhook row." : "At least one webhook URL row must remain.";
        using var disabled = ImRaii.Disabled(!canRemove);
        if (UiIconButton.Draw("remove", FontAwesomeIcon.TrashAlt, tooltip, Variant.Danger))
            _pendingRowRemovalIndex = index;
    }

    private void DrawCustomBanners()
    {
        using var card = UiCard.Begin("banners", CardStyle.Panel, "Custom Banners");
        if (!card.Success)
            return;

        UiText.Draw(
            "Replace the default banners in Discord embeds with your own images. "
                + "Click the folder button to browse your PC, or paste a full file path and press Enter or click away. "
                + "Supported formats: PNG, JPG, WebP.");

        using var columns = UiColumns.Begin("slots", [1f, 1f]);
        DrawBannerSlot(
            "No Gamba Available Banner",
            "idle",
            ref _idlePathDraft,
            ref _idleApplyError,
            _config.CustomIdleBannerFileName,
            SetIdleBanner);

        columns.Next();
        DrawBannerSlot(
            "Active Session Banner",
            "active",
            ref _activePathDraft,
            ref _activeApplyError,
            _config.CustomActiveBannerFileName,
            SetActiveBanner);
    }

    private void SetIdleBanner(string? fileName)
    {
        _config.CustomIdleBannerFileName = fileName;
        _config.Save();
    }

    private void SetActiveBanner(string? fileName)
    {
        _config.CustomActiveBannerFileName = fileName;
        _config.Save();
    }

    private void DrawBannerSlot(
        string label,
        string slotName,
        ref string pathDraft,
        ref string? applyError,
        string? customFileName,
        Action<string?> setFileName)
    {
        using var id = ImRaii.PushId(slotName);

        if (_pendingBrowse.Remove(slotName, out var pendingPath))
        {
            applyError = TryApplyBanner(pendingPath, slotName, setFileName);
            pathDraft = string.Empty;
        }

        var hasCustom = !string.IsNullOrWhiteSpace(customFileName);
        using (var columns = UiColumns.Begin("path", [1f, 0f], 0f))
        {
            UiTextField.Draw("value", label, ref pathDraft, PathBufferLength, "Path to an image on your PC");
            if (ImGui.IsItemDeactivatedAfterEdit() && !string.IsNullOrWhiteSpace(pathDraft))
            {
                applyError = TryApplyBanner(pathDraft, slotName, setFileName);
                if (applyError == null)
                    pathDraft = string.Empty;
            }

            columns.NextBelowLabel();
            if (UiIconButton.Draw("browse", FontAwesomeIcon.FolderOpen, "Browse for an image file on your PC."))
                OpenBannerDialog(label, slotName);

            if (hasCustom && DrawClearBanner())
            {
                _imageService.DeleteBanner(customFileName);
                _imageService.ReloadImages();
                setFileName(null);
                applyError = null;
            }
        }

        if (applyError != null)
            UiText.Draw(applyError, Tone.Error, TextSize.Small);

        if (hasCustom)
            DrawBannerPreview(customFileName!);
    }

    private void OpenBannerDialog(string label, string slotName)
    {
        _fileDialog.OpenFileDialog(
            $"Select {label}",
            "Image Files{.png,.jpg,.jpeg,.webp}",
            (success, paths) =>
            {
                if (success && paths.Count > 0)
                    _pendingBrowse[slotName] = paths[0];
            },
            1);
    }

    private void DrawBannerPreview(string fileName)
    {
        UiText.Draw($"Custom: {fileName}", Tone.Success, TextSize.Small);

        var path = _imageService.GetBannerPath(fileName);
        if (path == null)
            return;

        var picture = _imageService.GetFromPath(path);
        if (picture == null)
        {
            UiText.Draw("Preview loading...", Tone.Muted, TextSize.Small);
            return;
        }

        if (picture.Width <= 0 || picture.Height <= 0)
            return;

        var available = ImGui.GetContentRegionAvail().X / ImGuiHelpers.GlobalScale;
        var width = MathF.Min(available, BannerPreviewWidth);
        var height = width * picture.Height / picture.Width;
        UiImage.Draw(picture, new Vector2(width, height));
    }

    private string? TryApplyBanner(string sourcePath, string slotName, Action<string?> setFileName)
    {
        var trimmed = sourcePath.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return "Enter a file path first.";

        var saved = _imageService.SaveBanner(trimmed, slotName);
        if (saved == null)
            return "Could not copy file. Check the path and format (PNG, JPG, WebP).";

        _imageService.ReloadImages();
        setFileName(saved);
        return null;
    }

    private void FlushPendingRowRemoval()
    {
        if (_pendingRowRemovalIndex is not { } index)
            return;

        _pendingRowRemovalIndex = null;
        RemoveRowAt(index);
    }

    private void EnsureDiscordRowsPresent()
    {
        lock (_config)
        {
            if (_config.DiscordWebhooks.Count == 0)
            {
                _config.DiscordWebhooks.Add(new DiscordWebhookEntry());

                _config.Save();
            }

            GrowCommittedSnapshotsLocked(_config.DiscordWebhooks);
            ShrinkSnapshotsLocked(_config.DiscordWebhooks.Count);
        }
    }

    private void GrowCommittedSnapshotsLocked(IReadOnlyList<DiscordWebhookEntry> entries)
    {
        while (_lastCommittedUrls.Count < entries.Count)
        {
            var i = _lastCommittedUrls.Count;
            var seeded = entries[i].Url.Trim();
            _lastCommittedUrls.Add(seeded);

            var draftSeed = entries[i].Url.Length == 0 ? string.Empty : entries[i].Url;
            _urlDrafts.Add(draftSeed);
        }
    }

    private void ShrinkSnapshotsLocked(int targetCount)
    {
        while (_lastCommittedUrls.Count > targetCount)
        {
            _lastCommittedUrls.RemoveAt(_lastCommittedUrls.Count - 1);
            _urlDrafts.RemoveAt(_urlDrafts.Count - 1);
        }
    }

    private void ToggleEnabled(DiscordWebhookEntry entry, bool desired, int index)
    {
        CommitUrlDraftToEntry(entry, index);
        entry.Enabled = desired;
        _config.Save();

        KickApply(entry);
    }

    private void CommitUrlDraftToEntry(DiscordWebhookEntry entry, int index)
    {
        if (index < 0 || index >= _urlDrafts.Count || index >= _lastCommittedUrls.Count)
            return;

        var draft = _urlDrafts[index].Trim();
        _urlDrafts[index] = draft;

        var prior = _lastCommittedUrls[index].Trim();
        var changedUrl = prior != draft;

        if (changedUrl)
        {
            entry.MessageId = null;
            entry.PostFailed = false;
        }

        entry.Url = draft;
        _lastCommittedUrls[index] = draft;
    }

    private void EvaluateUrlCommitted(DiscordWebhookEntry entry, int index)
    {
        if (!ImGui.IsItemDeactivatedAfterEdit())
            return;

        CommitUrlDraftToEntry(entry, index);
        _config.Save();

        KickApply(entry);
    }

    private void InsertBlankBelow(int anchorIndex)
    {
        lock (_config)
        {
            var insertion = Math.Min(anchorIndex + 1, _config.DiscordWebhooks.Count);
            _config.DiscordWebhooks.Insert(insertion, new DiscordWebhookEntry());
            _lastCommittedUrls.Insert(insertion, string.Empty);
            _urlDrafts.Insert(insertion, string.Empty);

            _config.Save();
        }
    }

    private void RemoveRowAt(int index)
    {
        lock (_config)
        {
            if (_config.DiscordWebhooks.Count <= 1)
                return;

            if (index < 0 || index >= _config.DiscordWebhooks.Count)
                return;

            _config.DiscordWebhooks.RemoveAt(index);
            if (index < _lastCommittedUrls.Count)
                _lastCommittedUrls.RemoveAt(index);
            if (index < _urlDrafts.Count)
                _urlDrafts.RemoveAt(index);

            _config.Save();
        }
    }

    private void KickApply(DiscordWebhookEntry entry)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await _discordWebhook.ApplyEntryCommittedAsync(entry);
            }
            catch (Exception ex)
            {
                _log.Warning(ex, "Discord webhook delivery failed unexpectedly.");
            }
        });
    }

    private static void DrawSetupGuide()
    {
        using var card = UiCard.Begin("guide", CardStyle.Panel, "Webhook setup", stretch: true);
        if (!card.Success)
            return;

        UiNumberedStep.Draw(1, "In Discord, open the settings (gear icon) for the channel where your host card should appear.");
        UiNumberedStep.Draw(2, "Go to Integrations → Webhooks. Create or select a webhook, then copy its URL.");
        UiNumberedStep.Draw(3, "Paste the URL below. Tick 'Enable' when ready so the plugin can manage the message.");
        UiNumberedStep.Draw(4, "Use the + button to add webhooks and the bin to remove them. One row must always remain.");
        UiNumberedStep.Draw(5, "The embed updates during your session and reverts to 'No gamba available' when stopped.");
    }

    private static bool DrawClearBanner()
    {
        ImGui.SameLine();
        return UiIconButton.Draw("clear", FontAwesomeIcon.TrashAlt, "Remove custom banner and revert to default.", Variant.Danger);
    }
}
