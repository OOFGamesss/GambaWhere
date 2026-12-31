using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Plugin.Services;
using GambaWhere.API;
using GambaWhere.Config;
using GambaWhere.Models;
using GambaWhere.Services;
using PluginUI.Components;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

internal sealed partial class RecruitmentTab : IDisposable
{
    private const int PageSize = 12;
    private const float FilterStackWidth = 300f;
    private const float CheckboxDrop = 7f;

    private static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromSeconds(30);
    private static readonly string[] BankFilterOptions = { "Any", "Yes", "No" };

    private readonly string _postType;
    private readonly bool _isVenue;
    private readonly GambaWhereClient _client;
    private readonly ImageService _imageService;
    private readonly Configuration _config;
    private readonly GameStoreService _gameStoreService;
    private readonly PlayerInfoService _playerInfo;
    private readonly IChatGui _chatGui;
    private readonly IPluginLog _log;
    private readonly CancellationTokenSource _cts = new();
    private readonly HashSet<string> _selectedGameTypes = new();
    private readonly HashSet<string> _selectedDataCentres = new();

    private List<RecruitmentPost> _posts = new();
    private bool _hasLoaded;
    private volatile bool _isRefreshing;
    private volatile bool _lastRefreshFailed;
    private DateTime _nextAutoRefreshUtc;
    private int _page = 1;
    private int _totalPages = 1;
    private int _total;
    private bool _hasActiveFilters;
    private string _querySignature = string.Empty;
    private bool _includeNsfw;
    private int _bankFilter;
    private bool _wasFormShown;
    private float _listScroll;

    public RecruitmentTab(
        string postType,
        GambaWhereClient client,
        ImageService imageService,
        Configuration config,
        GameStoreService gameStoreService,
        PlayerInfoService playerInfo,
        IChatGui chatGui,
        IPluginLog log)
    {
        _postType = postType;
        _isVenue = postType == "venue";
        _client = client;
        _imageService = imageService;
        _config = config;
        _gameStoreService = gameStoreService;
        _playerInfo = playerInfo;
        _chatGui = chatGui;
        _log = log;

        _includeNsfw = _config.ShowNsfwRecruitment;

        _querySignature = BuildQuerySignature();
        TriggerRefresh();
    }

    public void RequestRefresh()
    {
        if (!_isRefreshing)
            TriggerRefresh();
    }

    public void Draw()
    {
        _includeNsfw = _config.ShowNsfwRecruitment;

        var isFormShown = _showForm;
        KeepScrollPosition(isFormShown);
        if (isFormShown)
        {
            DrawForm();
            return;
        }

        DrawToolbar();
        ApplyQueryChanges();
        DrawPaging();
        DrawPostList();
        DrawDetailsPopup();
        DrawProfilePopup();
    }

    private void KeepScrollPosition(bool isFormShown)
    {
        if (isFormShown == _wasFormShown)
            return;

        _wasFormShown = isFormShown;
        if (!isFormShown)
        {
            ImGui.SetScrollY(_listScroll);
            return;
        }

        _listScroll = ImGui.GetScrollY();
        ImGui.SetScrollY(0f);
    }

    private void DrawToolbar()
    {
        using var columns = UiColumns.Begin("toolbar", [1f, 0f]);
        DrawFilters();
        columns.NextBelowLabel();
        DrawCreateButton();
    }

    private void DrawFilters()
    {
        using var columns = UiColumns.Begin("filters", [1f, 1f, 1f], FilterStackWidth);
        UiMultiCombo.Draw("gameTypes", "Game Type", GambaEventsTab.KnownGameTypes, _selectedGameTypes);
        columns.Next();
        UiMultiCombo.Draw("dataCentres", "Data Centre", GambaEventsTab.KnownDataCentres, _selectedDataCentres);
        columns.Next();
        DrawBankFilter();
    }

    private void DrawBankFilter()
    {
        using var combo = UiCombo.Begin("bank", "Bank", BankFilterOptions[_bankFilter]);
        if (!combo.Success)
            return;

        for (var i = 0; i < BankFilterOptions.Length; i++)
        {
            if (combo.Option(BankFilterOptions[i], _bankFilter == i))
                _bankFilter = i;
        }
    }

    private void DrawCreateButton()
    {
        var label = _isVenue ? "Create Venue Post" : "Create Host Post";
        if (UiButton.Draw("create", FontAwesomeIcon.Plus, label, Variant.Success))
            BeginCreate();
    }

    private void DrawPaging()
    {
        using var columns = UiColumns.Begin("paging", [1f, 2f, 1f]);
        DrawNsfwToggle();
        columns.Next();
        DrawPageControls();
    }

    private void DrawNsfwToggle()
    {
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + (CheckboxDrop * ImGuiHelpers.GlobalScale));
        if (!UiCheckbox.Draw("showNsfw", "Show NSFW", ref _includeNsfw))
            return;

        _config.ShowNsfwRecruitment = _includeNsfw;
        _config.Save();
    }

    private void DrawPageControls()
    {
        if (!_hasLoaded || _total <= 0)
            return;

        var page = _page;
        var note = _total == 1 ? "1 post" : $"{_total} posts";
        using var disabled = ImRaii.Disabled(_isRefreshing);
        if (UiPagination.Draw("pages", ref page, _totalPages, note))
            GoToPage(page);
    }

    private void DrawPostList()
    {
        if (_lastRefreshFailed)
        {
            UiNotice.Draw("Server error fetching posts, please try again later.", Tone.Error);
            return;
        }

        if (!_hasLoaded)
        {
            DrawEmptyState("No posts loaded yet - press Refresh above.");
            return;
        }

        if (_posts.Count == 0)
        {
            DrawEmptyState(NoPostsText());
            return;
        }

        DrawCards();
    }

    private void DrawEmptyState(string text)
    {
        var icon = _isVenue ? FontAwesomeIcon.Store : FontAwesomeIcon.UserTie;
        UiEmptyState.Draw(icon, "No posts", text);
    }

    private string NoPostsText()
    {
        if (_hasActiveFilters)
            return "No posts match the current filters.";

        return _isVenue ? "No venues are recruiting right now." : "No hosts are looking right now.";
    }

    private string BuildQuerySignature()
    {
        var games = string.Join(",", _selectedGameTypes.OrderBy(g => g, StringComparer.Ordinal));
        var dcs = string.Join(",", _selectedDataCentres.OrderBy(d => d, StringComparer.Ordinal));
        return $"{games}|{dcs}|{_includeNsfw}|{_bankFilter}";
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

    private bool? BankFilterValue() => _bankFilter switch
    {
        1 => true,
        2 => false,
        _ => null,
    };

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

        var page = _page;
        var gameTypes = _selectedGameTypes.Count > 0 ? _selectedGameTypes.ToArray() : null;
        var dataCentres = _selectedDataCentres.Count > 0 ? _selectedDataCentres.ToArray() : null;
        var includeNsfw = _includeNsfw;
        var bank = BankFilterValue();
        var hasFilters = gameTypes != null || dataCentres != null || bank != null;

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _client.GetRecruitmentPageAsync(
                    _postType, page, PageSize, gameTypes, dataCentres, includeNsfw, bank, ct);
                if (ct.IsCancellationRequested)
                    return;

                if (result == null)
                {
                    _posts = new List<RecruitmentPost>();
                    _lastRefreshFailed = true;
                }
                else
                {
                    _posts = new List<RecruitmentPost>(result.Items);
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

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
