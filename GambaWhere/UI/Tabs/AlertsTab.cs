using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Plugin.Services;
using GambaWhere.Alerting;
using GambaWhere.API;
using GambaWhere.Config;
using GambaWhere.GameData;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public class AlertsTab
{
    private const string HelpText =
        "Get notified when an event matches your criteria.\n"
        + "Multiple selections in a field act as OR; fields combine as AND.\n"
        + "To be alerted when a host goes live, right-click them in game or in chat and choose \"Add to Gamba Where Alerts\".";
    private const string HostsTip =
        "Tip: right-click a player in game or in chat and choose \"Add to Gamba Where Alerts\".";
    private const string HostsDialogId = "hostsDialog";
    private const int AlertNameLength = 128;
    private const int HostNameLength = 15;
    private const int HostsBeforeScrolling = 6;
    private const float HostListHeight = 220f;
    private const float FilterStackWidth = 560f;

    private readonly Configuration _config;
    private readonly GambaWhereClient _client;
    private readonly IDataManager _dataManager;

    private volatile string[] _venueOptions = Array.Empty<string>();
    private volatile bool _isFetchingVenues;
    private bool _venuesFetched;

    private int? _pendingRowRemovalIndex;

    private string _hostFirstName = string.Empty;
    private string _hostLastName = string.Empty;
    private string? _hostWorld;
    private string _hostWorldSearch = string.Empty;
    private string _hostError = string.Empty;

    public AlertsTab(Configuration config, GambaWhereClient client, IDataManager dataManager)
    {
        _config = config;
        _client = client;
        _dataManager = dataManager;
    }

    public void Draw()
    {
        if (!_venuesFetched)
            FetchVenues();

        FlushPendingRowRemoval();

        UiNotice.Draw(HelpText);
        DrawAddButton();

        if (_config.Alerts.Count == 0)
        {
            UiEmptyState.Draw(FontAwesomeIcon.Bell, "No alerts configured", "Click + Add alert above to create one.");
            return;
        }

        for (var i = 0; i < _config.Alerts.Count; i++)
            DrawRule(_config.Alerts[i], i);
    }

    private void DrawAddButton()
    {
        if (!UiButton.Draw("addAlert", FontAwesomeIcon.Plus, "Add alert", Variant.Success))
            return;

        _config.Alerts.Add(new AlertRule());
        _config.Save();
    }

    private void DrawRule(AlertRule rule, int index)
    {
        using var id = ImRaii.PushId(index);
        using var card = UiCard.Begin("alert", CardStyle.Panel);
        if (!card.Success)
            return;

        DrawNameRow(rule, index);
        DrawEnabled(rule);
        if (rule.IsInert)
            UiNotice.Draw("(no criteria, will not fire)", Tone.Warning);

        if (DrawFilters(rule))
        {
            ResetHostForm();
            UiDialog.Open(HostsDialogId);
        }

        DrawHostsDialog(rule);
    }

    private void DrawNameRow(AlertRule rule, int index)
    {
        using var columns = UiColumns.Begin("nameRow", [1f, 0f], 0f);

        var name = rule.Name;
        if (UiTextField.Draw("name", "", ref name, AlertNameLength, "Alert name"))
            rule.Name = name;
        if (ImGui.IsItemDeactivatedAfterEdit())
            _config.Save();

        columns.Next();
        if (UiGuardedButton.DrawIcon("delete", FontAwesomeIcon.TrashAlt, "Deletes this alert.", Variant.Danger))
            _pendingRowRemovalIndex = index;
    }

    private void DrawEnabled(AlertRule rule)
    {
        var enabled = rule.Enabled;
        if (!UiCheckbox.Draw("enabled", "Enabled", ref enabled))
            return;

        rule.Enabled = enabled;
        _config.Save();
    }

    private bool DrawFilters(AlertRule rule)
    {
        using var columns = UiColumns.Begin("filters", [1f, 1f, 1f, 1f], FilterStackWidth);
        DrawFilter("games", "Games", GambaEventsTab.KnownGameTypes, rule.GameTypes);
        columns.Next();
        DrawFilter("dataCentres", "Data Centres", GambaEventsTab.KnownDataCentres, rule.DataCentres);
        columns.Next();
        DrawFilter("venues", "Venues", _venueOptions, rule.VenueNames);
        columns.NextBelowLabel();
        return UiButton.Draw("hosts", FontAwesomeIcon.Users, $"Hosts: {HostPreview(rule)}", Variant.Secondary, fill: true);
    }

    private void DrawFilter(string id, string label, IReadOnlyList<string> options, HashSet<string> selected)
    {
        if (UiMultiCombo.Draw(id, label, options, selected))
            _config.Save();
    }

    private void DrawHostsDialog(AlertRule rule)
    {
        using var dialog = UiDialog.Begin(HostsDialogId, "Hosts", HostsTip, "Close");
        if (!dialog.Success)
            return;

        DrawWatchedHosts(rule);
        UiDivider.Draw();
        DrawAddHostForm(rule);
    }

    private void DrawWatchedHosts(AlertRule rule)
    {
        if (rule.HostNames.Count == 0)
        {
            UiText.Draw("No hosts watched.", Tone.Muted);
            return;
        }

        var pendingRemoval = DrawHostList(rule);
        if (pendingRemoval == null)
            return;

        rule.HostNames.Remove(pendingRemoval);
        _config.Save();
    }

    private void DrawAddHostForm(AlertRule rule)
    {
        using (var names = UiColumns.Begin("hostName", [1f, 1f], 0f))
        {
            UiTextField.Draw("firstName", "First name", ref _hostFirstName, HostNameLength);
            names.Next();
            UiTextField.Draw("lastName", "Last name", ref _hostLastName, HostNameLength);
        }

        using (var world = UiColumns.Begin("hostWorld", [1f, 0f], 0f))
        {
            WorldSearchCombo.Draw("world", "World", WorldList.Public(_dataManager), ref _hostWorld, ref _hostWorldSearch);
            world.NextBelowLabel();
            if (UiButton.Draw("add", FontAwesomeIcon.Plus, "Add"))
                AddHost(rule);
        }

        if (_hostError.Length > 0)
            UiNotice.Draw(_hostError, Tone.Warning);
    }

    private void AddHost(AlertRule rule)
    {
        _hostError = string.Empty;

        var firstName = _hostFirstName.Trim();
        var lastName = _hostLastName.Trim();

        if (firstName.Length == 0 || lastName.Length == 0)
        {
            _hostError = "Enter both a first and last name.";
            return;
        }

        if (!IsValidNamePart(firstName) || !IsValidNamePart(lastName))
        {
            _hostError = "Names may only contain letters, apostrophes and hyphens.";
            return;
        }

        var entry = HostNameMatcher.BuildEntry(firstName, lastName, _hostWorld);
        var key = HostNameMatcher.MatchKey(entry);

        foreach (var existing in rule.HostNames)
        {
            if (!string.Equals(HostNameMatcher.MatchKey(existing), key, StringComparison.Ordinal))
                continue;

            _hostError = "That host is already watched.";
            return;
        }

        rule.HostNames.Add(entry);
        _config.Save();

        _hostFirstName = string.Empty;
        _hostLastName = string.Empty;
        _hostWorld = null;
        _hostWorldSearch = string.Empty;
    }

    private void ResetHostForm()
    {
        _hostFirstName = string.Empty;
        _hostLastName = string.Empty;
        _hostWorld = null;
        _hostWorldSearch = string.Empty;
        _hostError = string.Empty;
    }

    private void FlushPendingRowRemoval()
    {
        if (_pendingRowRemovalIndex is not { } index)
            return;
        _pendingRowRemovalIndex = null;
        if (index >= 0 && index < _config.Alerts.Count)
        {
            _config.Alerts.RemoveAt(index);
            _config.Save();
        }
    }

    private void FetchVenues()
    {
        if (_isFetchingVenues)
            return;
        _isFetchingVenues = true;
        _venuesFetched = true;
        _ = Task.Run(async () =>
        {
            var venues = await _client.GetVenuesAsync();
            _venueOptions = venues;
            _isFetchingVenues = false;
        });
    }

    private static string? DrawHostList(AlertRule rule)
    {
        if (rule.HostNames.Count <= HostsBeforeScrolling)
        {
            using var list = UiList.Begin();
            return DrawHostRows(rule);
        }

        using var area = UiScrollArea.Begin("hostList", HostListHeight);
        return area.Success ? DrawHostRows(rule) : null;
    }

    private static string? DrawHostRows(AlertRule rule)
    {
        string? pendingRemoval = null;

        foreach (var entry in rule.HostNames)
        {
            using var row = UiRow.Begin(entry);
            if (row.Action("remove", FontAwesomeIcon.Times, "Stops watching this host."))
                pendingRemoval = entry;

            row.FittedText(HostNameMatcher.DisplayText(entry), Tone.Primary);
        }

        return pendingRemoval;
    }

    private static bool IsValidNamePart(string text)
    {
        foreach (var ch in text)
        {
            if (!char.IsLetter(ch) && ch != '\'' && ch != '-')
                return false;
        }

        return true;
    }

    private static string HostPreview(AlertRule rule)
    {
        if (rule.HostNames.Count > 1)
            return $"{rule.HostNames.Count} selected";

        foreach (var entry in rule.HostNames)
        {
            HostNameMatcher.ParseEntry(entry, out var name, out _);
            return name;
        }

        return "Any";
    }
}
