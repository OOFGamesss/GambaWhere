using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Plugin.Services;
using GambaWhere.API;
using GambaWhere.Games;
using GambaWhere.Models;
using GambaWhere.Partyfinder;
using GambaWhere.Services;
using GambaWhere.UI.CardEffects;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class GambaEventsTab : IDisposable
{
    private const int PageSize = 12;
    private const float FilterStackWidth = 480f;
    private const string RefreshLabel = "Refresh";
    private const string RefreshingLabel = "Refreshing...";

    public static readonly string[] KnownDataCentres =
    {
        "Aether", "Crystal", "Dynamis", "Primal",
        "Chaos", "Light", "Shadow",
        "Elemental", "Gaia", "Mana", "Meteor",
        "Materia"
    };

    private static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromSeconds(30);
    private static readonly string[] SortOptions = { "Default", "Venue Name", "Host Name", "Game Type" };

    private readonly GambaWhereClient _client;
    private readonly ImageService _imageService;
    private readonly LifestreamService _teleport;
    private readonly PlayerInfoService _playerInfo;
    private readonly PartyFinderLocator _pfLocator;
    private readonly IPluginLog _log;
    private readonly HashSet<string> _selectedGameTypes = new();
    private readonly HashSet<string> _selectedDataCentres = new();
    private readonly CancellationTokenSource _cts = new();

    private List<EventResponse> _events = new();
    private bool _hasLoaded;
    private volatile bool _isRefreshing;
    private volatile bool _lastRefreshFailed;
    private DateTime _nextAutoRefreshUtc;

    private int _page = 1;
    private int _totalPages = 1;
    private int _total;
    private bool _hasActiveFilters;
    private int _sortBy = 0;
    private string _querySignature = string.Empty;

    public GambaEventsTab(GambaWhereClient client, ImageService imageService, LifestreamService teleport, PlayerInfoService playerInfo, PartyFinderLocator pfLocator, IPluginLog log)
    {
        _client = client;
        _imageService = imageService;
        _teleport = teleport;
        _playerInfo = playerInfo;
        _pfLocator = pfLocator;
        _log = log;

        _querySignature = BuildQuerySignature();
    }

    public static string[] KnownGameTypes => GameCategories.Keys;

    public void EnsureLoaded()
    {
        if (!_hasLoaded && !_isRefreshing)
            TriggerRefresh();
    }

    public void RequestRefresh()
    {
        if (!_isRefreshing)
            TriggerRefresh();
    }

    public void ExpandAndScrollTo(string characterName)
    {
        _pendingScrollCharacter = characterName;
        _pendingScrollEventId = null;
        _scrollFramesLeft = ScrollSettleFrames;

        var match = _events.FirstOrDefault(e => e.CharacterName == characterName);
        _infoPopupEventId = match?.Id;
        _openInfoRequested = match != null;
    }

    public void Tick()
    {
        if (_isRefreshing)
            return;

        if (DateTime.UtcNow < _nextAutoRefreshUtc)
            return;

        TriggerRefresh();
    }

    public void Draw()
    {
        DrawFilters();
        DrawPagination();
        DrawEventList();
        DrawInfoDialog();
        DrawProfilePopup();
    }

    public static string InferDataCentre(string location)
    {
        if (string.IsNullOrEmpty(location))
            return "Unknown";

        foreach (var dc in KnownDataCentres)
        {
            if (location.Contains(dc, StringComparison.OrdinalIgnoreCase))
                return dc;
        }

        return "Unknown";
    }

    private void DrawFilters()
    {
        using var card = UiCard.Begin("filters", CardStyle.Panel);
        if (!card.Success)
            return;

        using var columns = UiColumns.Begin("filterFields", [1f, 1f, 1f, 0f], FilterStackWidth);
        var isChanged = DrawSortCombo();

        columns.Next();
        if (UiMultiCombo.Draw("gameTypes", "Game Type", KnownGameTypes, _selectedGameTypes, tooltip: "Filter by game type"))
            isChanged = true;

        columns.Next();
        if (UiMultiCombo.Draw("dataCentres", "Data Centre", KnownDataCentres, _selectedDataCentres, tooltip: "Filter by data centre"))
            isChanged = true;

        columns.NextBelowLabel();
        DrawRefreshButton();

        if (isChanged)
            ApplyQueryChanges();
    }

    private bool DrawSortCombo()
    {
        using var combo = UiCombo.Begin("sort", "Sort", SortOptions[_sortBy], ComboStyle.Filled, "Sort events");
        if (!combo.Success)
            return false;

        var isChanged = false;
        for (var i = 0; i < SortOptions.Length; i++)
        {
            if (!combo.Option(SortOptions[i], _sortBy == i))
                continue;

            _sortBy = i;
            isChanged = true;
        }

        return isChanged;
    }

    private void DrawRefreshButton()
    {
        var isRefreshing = _isRefreshing;
        var label = isRefreshing ? RefreshingLabel : RefreshLabel;
        var widestLabel = UiButton.MeasureWidth(FontAwesomeIcon.Sync, RefreshingLabel, ButtonSize.Normal);

        using var disabled = ImRaii.Disabled(isRefreshing);
        if (UiButton.Draw("refresh", FontAwesomeIcon.Sync, label, Variant.Secondary, minimumWidth: widestLabel))
            TriggerRefresh();
    }

    private void DrawPagination()
    {
        if (!_hasLoaded || _total <= 0)
            return;

        var page = _page;
        var note = _total == 1 ? "1 event" : $"{_total} events";

        using var disabled = ImRaii.Disabled(_isRefreshing);
        if (UiPagination.Draw("pages", ref page, _totalPages, note))
            GoToPage(page);
    }

    private void DrawEventList()
    {
        if (_lastRefreshFailed)
        {
            UiNotice.Draw("Server error fetching events, please try again later.", Tone.Error);
            return;
        }

        if (!_hasLoaded)
        {
            UiNotice.Draw("No events loaded yet - press Refresh above.", Tone.Muted);
            return;
        }

        if (_events.Count == 0)
        {
            var message = _hasActiveFilters
                ? "No events match the current filters."
                : "No active events found.";
            UiEmptyState.Draw(FontAwesomeIcon.Dice, message, string.Empty);
            return;
        }

        DrawCardGrid(_events);
    }

    private string BuildQuerySignature()
    {
        var games = string.Join(",", _selectedGameTypes.OrderBy(g => g, StringComparer.Ordinal));
        var dcs = string.Join(",", _selectedDataCentres.OrderBy(d => d, StringComparer.Ordinal));
        return $"{_sortBy}|{games}|{dcs}";
    }

    private void ApplyQueryChanges()
    {
        var signature = BuildQuerySignature();
        if (signature == _querySignature)
            return;

        _querySignature = signature;
        _page = 1;
        TriggerRefresh();
    }

    private void GoToPage(int page)
    {
        var clamped = Math.Clamp(page, 1, Math.Max(1, _totalPages));
        if (clamped == _page)
            return;

        _page = clamped;
        TriggerRefresh();
    }

    private void TriggerRefresh()
    {
        if (_cts.IsCancellationRequested) return;
        _isRefreshing = true;
        _nextAutoRefreshUtc = DateTime.UtcNow + AutoRefreshInterval;
        var ct = _cts.Token;

        var page = _page;
        var sort = SortParam(_sortBy);
        var gameTypes = _selectedGameTypes.Count > 0 ? _selectedGameTypes.ToArray() : null;
        var dataCentres = _selectedDataCentres.Count > 0 ? _selectedDataCentres.ToArray() : null;
        var hasFilters = gameTypes != null || dataCentres != null;

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _client.GetEventsPageAsync(page, PageSize, sort, gameTypes, dataCentres, ct);
                if (ct.IsCancellationRequested) return;

                if (result == null)
                {
                    _events = new List<EventResponse>();
                    _lastRefreshFailed = true;
                }
                else
                {
                    _events = new List<EventResponse>(result.Items);
                    _total = result.Total;
                    _totalPages = Math.Max(1, result.TotalPages);
                    _hasActiveFilters = hasFilters;
                    _lastRefreshFailed = false;

                    if (_page > _totalPages)
                    {
                        _page = _totalPages;
                        _isRefreshing = false;
                        _hasLoaded = true;
                        TriggerRefresh();
                        return;
                    }
                }

                _hasLoaded = true;
                _isRefreshing = false;
            }
            catch (OperationCanceledException)
            {
                _isRefreshing = false;
            }
        }, ct);
    }

    private EventResponse? FindEvent(string? id)
    {
        if (id == null)
            return null;

        foreach (var ev in _events)
        {
            if (ev.Id == id)
                return ev;
        }

        return null;
    }

    private static string? SortParam(int index) => index switch
    {
        1 => "venue",
        2 => "host",
        3 => "game",
        _ => null,
    };

    private static CardEffectType GetCardEffect(EventResponse ev) =>
        CardEffectResolver.Resolve(ev.CardEffectStyle, ev.Booster);

    private static string VenueLine(string? venueName)
    {
        if (string.IsNullOrWhiteSpace(venueName) || venueName == "No Venue")
            return string.Empty;

        return $"@ {venueName}";
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
