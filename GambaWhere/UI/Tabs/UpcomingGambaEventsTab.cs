using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.API;
using GambaWhere.Games;
using GambaWhere.Models;
using GambaWhere.Services;
using GambaWhere.UI.CardEffects;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class UpcomingGambaEventsTab : IDisposable
{
    private const int PageSize = 12;
    private const float FilterStackWidth = 480f;
    private const string RefreshLabel = "Refresh";
    private const string RefreshingLabel = "Refreshing...";

    private static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromSeconds(30);
    private static readonly string[] SortOptions = { "Soonest", "Venue Name", "Host Name", "Game Type" };

    private readonly GambaWhereClient _client;
    private readonly ImageService _imageService;
    private readonly ScheduledSessionService _scheduledSessions;
    private readonly PlayerInfoService _playerInfo;
    private readonly HashSet<string> _selectedGameTypes = new();
    private readonly HashSet<string> _selectedDataCentres = new();
    private readonly CancellationTokenSource _cts = new();

    private List<ScheduledEventResponse> _schedules = new();
    private bool _hasLoaded;
    private volatile bool _isRefreshing;
    private volatile bool _lastRefreshFailed;
    private DateTime _nextAutoRefreshUtc;

    private int _page = 1;
    private int _totalPages = 1;
    private int _total;
    private bool _hasActiveFilters;
    private bool _thisCharacterOnly;
    private string? _currentCharacterName;
    private int _sortBy;
    private string _querySignature = string.Empty;

    public UpcomingGambaEventsTab(
        GambaWhereClient client,
        ImageService imageService,
        ScheduledSessionService scheduledSessions,
        PlayerInfoService playerInfo)
    {
        _client = client;
        _imageService = imageService;
        _scheduledSessions = scheduledSessions;
        _playerInfo = playerInfo;

        _querySignature = BuildQuerySignature();
    }

    public static string[] KnownGameTypes => GameCategories.Keys;

    public void EnsureLoaded()
    {
        _currentCharacterName = _playerInfo.GetCharacterName();

        if (!_hasLoaded && !_isRefreshing)
            TriggerRefresh();
    }

    public void RequestRefresh()
    {
        if (!_isRefreshing)
            TriggerRefresh();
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
        _currentCharacterName = _playerInfo.GetCharacterName();

        DrawFilters();
        DrawPagination();
        DrawScheduleList();
        DrawInfoDialog();
        DrawProfilePopup();
        DrawCancelDialog();
        DrawStartWarningDialog();
        DrawEditDialog();
    }

    private void DrawFilters()
    {
        using var card = UiCard.Begin("filters", CardStyle.Panel);
        if (!card.Success)
            return;

        var isChanged = DrawFilterFields();
        if (DrawThisCharacterToggle())
            isChanged = true;

        if (isChanged)
            ApplyQueryChanges();
    }

    private bool DrawFilterFields()
    {
        var isChanged = false;

        using var columns = UiColumns.Begin("filterFields", [1f, 1f, 1f, 0f], FilterStackWidth);
        using (ImRaii.Disabled(_thisCharacterOnly))
        {
            if (DrawSortCombo())
                isChanged = true;

            columns.Next();
            if (UiMultiCombo.Draw("gameTypes", "Game Type", KnownGameTypes, _selectedGameTypes, tooltip: "Filter by game type"))
                isChanged = true;

            columns.Next();
            if (UiMultiCombo.Draw("dataCentres", "Data Centre", GambaEventsTab.KnownDataCentres, _selectedDataCentres, tooltip: "Filter by data centre"))
                isChanged = true;
        }

        columns.NextBelowLabel();
        DrawRefreshButton();
        return isChanged;
    }

    private bool DrawSortCombo()
    {
        using var combo = UiCombo.Begin("sort", "Sort", SortOptions[_sortBy], ComboStyle.Filled, "Sort scheduled sessions");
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

    private bool DrawThisCharacterToggle()
    {
        var isLoggedIn = _playerInfo.IsLoggedIn;
        var tooltip = isLoggedIn
            ? "Show only the sessions scheduled on the character you are logged in as."
            : "Log in to filter by your own character.";

        using var disabled = ImRaii.Disabled(!isLoggedIn);
        return UiCheckbox.Draw("thisCharacter", "This Character", ref _thisCharacterOnly, tooltip);
    }

    private void DrawPagination()
    {
        if (_thisCharacterOnly || !_hasLoaded || _total <= 0)
            return;

        var page = _page;
        var note = _total == 1 ? "1 session" : $"{_total} sessions";

        using var disabled = ImRaii.Disabled(_isRefreshing);
        if (UiPagination.Draw("pages", ref page, _totalPages, note))
            GoToPage(page);
    }

    private void DrawScheduleList()
    {
        if (_lastRefreshFailed)
        {
            UiNotice.Draw("Server error fetching scheduled sessions, please try again later.", Tone.Error);
            return;
        }

        if (!_hasLoaded)
        {
            UiNotice.Draw("No scheduled sessions loaded yet - press Refresh above.", Tone.Muted);
            return;
        }

        if (_schedules.Count == 0)
        {
            DrawEmptyList();
            return;
        }

        DrawCardGrid(_schedules);
    }

    private void DrawEmptyList()
    {
        if (_thisCharacterOnly)
        {
            UiEmptyState.Draw(FontAwesomeIcon.CalendarAlt, "This character has nothing scheduled.", "Book one from the Host Gamba tab.");
            return;
        }

        if (_hasActiveFilters)
        {
            UiEmptyState.Draw(FontAwesomeIcon.CalendarAlt, "No scheduled sessions match the current filters.", string.Empty);
            return;
        }

        UiEmptyState.Draw(FontAwesomeIcon.CalendarAlt, "Nothing scheduled yet.", "Host one from the Host Gamba tab.");
    }

    private string BuildQuerySignature()
    {
        var games = string.Join(",", _selectedGameTypes.OrderBy(g => g, StringComparer.Ordinal));
        var dcs = string.Join(",", _selectedDataCentres.OrderBy(d => d, StringComparer.Ordinal));
        return $"{_thisCharacterOnly}|{_sortBy}|{games}|{dcs}";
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
        if (_cts.IsCancellationRequested)
            return;

        _isRefreshing = true;
        _nextAutoRefreshUtc = DateTime.UtcNow + AutoRefreshInterval;
        var ct = _cts.Token;

        if (_thisCharacterOnly)
        {
            TriggerThisCharacterRefresh(_currentCharacterName, ct);
            return;
        }

        var page = _page;
        var sort = SortParam(_sortBy);
        var gameTypes = _selectedGameTypes.Count > 0 ? _selectedGameTypes.ToArray() : null;
        var dataCentres = _selectedDataCentres.Count > 0 ? _selectedDataCentres.ToArray() : null;
        var hasFilters = gameTypes != null || dataCentres != null;

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _client.GetScheduledPageAsync(page, PageSize, sort, gameTypes, dataCentres, ct);
                if (ct.IsCancellationRequested)
                    return;

                if (result == null)
                {
                    _schedules = new List<ScheduledEventResponse>();
                    _lastRefreshFailed = true;
                }
                else
                {
                    _schedules = new List<ScheduledEventResponse>(result.Items);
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

    private void TriggerThisCharacterRefresh(string? characterName, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(characterName))
        {
            _schedules = new List<ScheduledEventResponse>();
            _total = 0;
            _totalPages = 1;
            _page = 1;
            _lastRefreshFailed = false;
            _hasLoaded = true;
            _isRefreshing = false;
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _client.GetScheduledAsync(characterName, ct);
                if (ct.IsCancellationRequested)
                    return;

                if (result == null)
                {
                    _schedules = new List<ScheduledEventResponse>();
                    _lastRefreshFailed = true;
                }
                else
                {
                    _schedules = result.OrderBy(s => s.ScheduledFor).ToList();
                    _total = _schedules.Count;
                    _totalPages = 1;
                    _page = 1;
                    _hasActiveFilters = false;
                    _lastRefreshFailed = false;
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

    private ScheduledEventResponse? FindSchedule(string? id)
    {
        if (id == null)
            return null;

        foreach (var schedule in _schedules)
        {
            if (schedule.Id == id)
                return schedule;
        }

        return null;
    }

    private static string? SortParam(int index) => index switch
    {
        1 => "venue",
        2 => "host",
        3 => "game",
        _ => "soonest",
    };

    private static CardEffectType GetCardEffect(ScheduledEventResponse schedule) =>
        CardEffectResolver.Resolve(schedule.CardEffectStyle, schedule.Booster);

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
