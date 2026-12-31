using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GambaWhere.API;
using GambaWhere.Config;
using GambaWhere.Games;
using GambaWhere.Services;
using GambaWhere.State;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class HostGambaTab
{
    private const string NoVenue = "No Venue";

    private readonly SessionService _sessionService;
    private readonly PlayerInfoService _playerInfo;
    private readonly GambaWhereClient _client;
    private readonly HostSessions _sessions;
    private readonly Configuration _config;
    private readonly HostFormState _form;
    private readonly ImageService _imageService;
    private readonly CategoryService _categoryService;
    private readonly ScheduledSessionService _scheduledSessions;
    private readonly SessionRulesEditor _rulesEditor;

    private IRuleConfig[] _ruleConfigs;
    private string _selectedGameKey = string.Empty;
    private volatile bool _isFetchingVenues;

    public HostGambaTab(
        SessionService sessionService,
        PlayerInfoService playerInfo,
        GambaWhereClient client,
        HostSessions sessions,
        Configuration config,
        HostFormState form,
        ImageService imageService,
        CategoryService categoryService,
        ScheduledSessionService scheduledSessions,
        SessionRulesEditor rulesEditor)
    {
        _sessionService = sessionService;
        _playerInfo = playerInfo;
        _client = client;
        _sessions = sessions;
        _config = config;
        _form = form;
        _imageService = imageService;
        _categoryService = categoryService;
        _scheduledSessions = scheduledSessions;
        _rulesEditor = rulesEditor;

        _ruleConfigs = PresetRules.CreateRuleConfigs();
        ClampSelectedGameIndex();
        _form.RuleConfig = _ruleConfigs[_form.SelectedGameIndex];
        _selectedGameKey = GetSelectedGameType();
        LoadSelectedPreset();
        FetchVenues();

        GameCategories.Changed += OnCategoriesChanged;
    }

    public Func<IReadOnlyList<HostRuleSource>>? GetHostAutomaticRuleSources { get; set; }

    private string[] GameTypes => GameCategories.Keys;

    public string GetSelectedGameType() => GameTypes[_form.SelectedGameIndex];

    public void SelectGame(string gameType)
    {
        var index = Array.IndexOf(GameTypes, gameType);
        if (index < 0 || index == _form.SelectedGameIndex)
            return;

        _form.SelectedGameIndex = index;
        OnGameTypeChanged();
    }

    public void SelectRuleSourceByName(string name)
    {
        var sources = GetSources();
        for (var i = 0; i < sources.Count; i++)
        {
            if (string.Equals(sources[i].Name, name, StringComparison.Ordinal))
            {
                _form.SelectedRuleSourceIndex = i + 1;
                return;
            }
        }
    }

    public void OnSelected()
    {
        _categoryService.RequestRefresh();
        FetchVenues();
    }

    public void Draw()
    {
        var sessions = _sessions.Snapshot();

        if (_showScheduleForm)
            DrawScheduleForm();
        else if (sessions.Count == 0 || _showNewSessionForm)
            DrawConfigForm(sessions.Count);
        else
            DrawSessionList(sessions);

        DrawScheduledConfirmDialog();
    }

    private void DrawConfigForm(int sessionCount)
    {
        DrawSetupAndPresets();
        DrawRulesCard();
        DrawSessionDetailsCard();
        DrawStartCard(sessionCount);
    }

    private void DrawSetupAndPresets()
    {
        using var columns = UiColumns.Begin("setupAndPresets", [1f, 1f]);
        DrawSetupCard();
        columns.Next();
        DrawPresetsCard();
    }

    private void OnCategoriesChanged()
    {
        var previous = _selectedGameKey;
        _ruleConfigs = PresetRules.CreateRuleConfigs();
        ClampSelectedGameIndex();

        if (!string.IsNullOrEmpty(previous))
        {
            var index = Array.IndexOf(GameTypes, previous);
            if (index >= 0)
                _form.SelectedGameIndex = index;
        }

        _form.RuleConfig = _ruleConfigs[_form.SelectedGameIndex];
        _selectedGameKey = GetSelectedGameType();
        LoadSelectedPreset();
        _config.EnsureDefaultPresets();
    }

    private void ClampSelectedGameIndex()
    {
        if (GameTypes.Length == 0)
        {
            _form.SelectedGameIndex = 0;
            return;
        }

        if (_form.SelectedGameIndex < 0 || _form.SelectedGameIndex >= GameTypes.Length)
            _form.SelectedGameIndex = 0;
    }

    private void FetchVenues()
    {
        if (_isFetchingVenues)
            return;

        _isFetchingVenues = true;
        _ = Task.Run(async () =>
        {
            var venues = await _client.GetVenuesAsync();
            VenueSearchCombo.SetVenues(venues);
            _isFetchingVenues = false;
        });
    }

    private static void DrawFact(string label, string value, Tone tone = Tone.Primary)
    {
        using var list = UiList.Begin();
        UiText.Draw(label, Tone.Muted, TextSize.Small);
        UiText.Draw(value, tone);
    }

    private static void DrawCharacterCount(string text, bool isOverLimit)
    {
        var tone = isOverLimit ? Tone.Error : Tone.Muted;
        UiText.Draw(text, tone, TextSize.Small);
    }

    public void Dispose()
    {
        GameCategories.Changed -= OnCategoriesChanged;
    }
}
