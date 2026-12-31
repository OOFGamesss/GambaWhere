using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Config;
using GambaWhere.Models;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

internal sealed partial class RecruitmentTab
{
    private const string NoPlugins = "None";
    private const string NoProfile = "None";
    private const string StartHourLabel = "Start hour (ST)";
    private const string StartMinuteLabel = "Start minute";
    private const string EndHourLabel = "End hour (ST)";
    private const string EndMinuteLabel = "End minute";
    private const int LongestDiscord = 64;
    private const int LongestDescription = 255;
    private const int LastHour = 23;
    private const int LastMinute = 59;
    private const float FieldStackWidth = 480f;
    private const float ScheduleLineWidth = 580f;
    private const float ActionsStackWidth = 240f;

    internal static readonly string[] DaysOfWeek =
        { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

    private static readonly string[] NsfwOptions = { "SFW", "NSFW", "Both" };
    private static readonly float[] ScheduleWeights = [6f, 5f, 5f, 5f, 5f];

    private readonly Dictionary<string, DaySchedule> _formSchedule =
        DaysOfWeek.ToDictionary(d => d, _ => new DaySchedule());
    private readonly HashSet<string> _formGames = new();
    private readonly HashSet<string> _formCompanionPlugins = new();

    private bool _showForm;
    private string? _editingId;
    private bool _isSubmitting;
    private string? _formStatus;
    private string? _shownStatus;
    private volatile bool _isFetchingVenues;
    private string? _formVenueName;
    private string _formDataCentre = "Aether";
    private bool _formBank;
    private int _formNsfw;
    private string _formDescription = string.Empty;
    private string _formDiscord = string.Empty;
    private string? _formProfileId;
    private IReadOnlyList<GameStoreGame>? _companionPluginSource;
    private string[] _companionPluginOptions = [];

    private void BeginCreate()
    {
        ResetForm();
        _editingId = null;
        _formProfileId = _config.SelectedProfileId;
        _formCompanionPlugins.Add(NoPlugins);
        _showForm = true;
        _formStatus = null;
        FetchVenues();
    }

    private void BeginEdit(RecruitmentPost post)
    {
        ResetForm();
        _editingId = post.Id;
        _formVenueName = post.VenueName;
        _formDataCentre = post.DataCentre;
        foreach (var entry in post.Schedule)
        {
            if (!_formSchedule.TryGetValue(entry.Day, out var ds))
                continue;
            ds.On = true;
            ds.StartHour = entry.StartHour;
            ds.StartMinute = entry.StartMinute;
            ds.EndHour = entry.EndHour;
            ds.EndMinute = entry.EndMinute;
        }
        _formBank = post.Bank;
        _formNsfw = Math.Max(0, Array.IndexOf(NsfwOptions, post.Nsfw));
        _formDescription = post.Description ?? string.Empty;
        foreach (var g in post.Games) _formGames.Add(g);
        _formDiscord = post.Discord ?? string.Empty;
        foreach (var c in post.CompanionPlugins) _formCompanionPlugins.Add(c);
        _formProfileId = _config.SelectedProfileId;
        _showForm = true;
        _formStatus = null;
        FetchVenues();
    }

    private void FetchVenues()
    {
        if (!_isVenue || _isFetchingVenues)
            return;

        _isFetchingVenues = true;
        _ = Task.Run(async () =>
        {
            var venues = await _client.GetVenuesAsync();
            VenueSearchCombo.SetVenues(venues);
            _isFetchingVenues = false;
        });
    }

    private void ResetForm()
    {
        _formVenueName = null;
        _formDataCentre = "Aether";
        foreach (var ds in _formSchedule.Values)
            ds.Reset();
        _formBank = false;
        _formNsfw = 0;
        _formDescription = string.Empty;
        _formGames.Clear();
        _formDiscord = string.Empty;
        _formCompanionPlugins.Clear();
        _formProfileId = null;
    }

    private void DrawForm()
    {
        if (_isVenue)
            DrawVenueCard();
        else
            DrawHostCard();

        DrawScheduleCard();
        DrawDetailsCard();

        var status = _formStatus;
        if (!string.IsNullOrEmpty(status))
            UiNotice.Draw(status, Tone.Error);

        DrawFormActions();
        ScrollToNewStatus(status);
    }

    private void DrawVenueCard()
    {
        using var card = UiCard.Begin("venue", CardStyle.Panel, "Venue");
        if (!card.Success)
            return;

        VenueSearchCombo.Draw("venuePicker", string.Empty, ref _formVenueName, _config.FavouriteVenues, _config.Save);
        if (_isFetchingVenues)
            UiText.Draw("Refreshing venue list...", Tone.Muted, TextSize.Small);
    }

    private void DrawHostCard()
    {
        using var card = UiCard.Begin("host", CardStyle.Panel, "Host Profile");
        if (!card.Success)
            return;

        var character = _playerInfo.GetCharacterName();
        UiNotice.DrawValue("Posting as", character != null ? FormatNameWorld(character) : "Not logged in");

        using var columns = UiColumns.Begin("hostFields", [1f, 1f, 1f]);
        DrawProfilePicker();
        columns.Next();
        DrawCompanionPlugins();
        columns.Next();
        UiTextField.Draw("discord", "Discord username (optional)", ref _formDiscord, LongestDiscord);
    }

    private void DrawProfilePicker()
    {
        var selected = GetFormProfile();
        var path = selected != null ? _imageService.GetProfileImagePath(selected.ImageFileName) : null;
        var picture = path != null ? _imageService.GetFromPath(path) : null;

        using var columns = UiColumns.Begin("profile", [0f, 1f], 0f);
        ProfileAvatar.Draw(_imageService, picture, CardPictureSize, null, false);
        columns.Next();
        DrawProfileCombo(selected);

        if (selected == null && _config.Profiles.Count == 0)
            UiText.Draw("Create one on the Profiles tab.", Tone.Muted, TextSize.Small);
    }

    private void DrawProfileCombo(GambaProfile? selected)
    {
        using var combo = UiCombo.Begin("picture", "Profile picture", selected?.Name ?? NoProfile);
        if (!combo.Success)
            return;

        if (combo.Option(NoProfile, selected == null))
            _formProfileId = null;

        foreach (var profile in _config.Profiles)
        {
            using var id = ImRaii.PushId(profile.Id);
            if (combo.Option(profile.Name, profile.Id == _formProfileId))
                _formProfileId = profile.Id;
        }
    }

    private void DrawCompanionPlugins()
    {
        RefreshCompanionPluginOptions();

        var hadNone = _formCompanionPlugins.Remove(NoPlugins);
        var changed = UiMultiCombo.Draw("plugins", "Companion plugins", _companionPluginOptions, _formCompanionPlugins, NoPlugins);
        var isCleared = changed && _formCompanionPlugins.Count == 0;
        var isUntouched = hadNone && !changed;
        if (isCleared || isUntouched)
            _formCompanionPlugins.Add(NoPlugins);
    }

    private void RefreshCompanionPluginOptions()
    {
        var games = _gameStoreService.Games;
        if (ReferenceEquals(games, _companionPluginSource))
            return;

        _companionPluginSource = games;
        _companionPluginOptions = games
            .Select(g => g.Name)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Append("Other Plugins")
            .ToArray();
    }

    private void DrawScheduleCard()
    {
        var hint = _isVenue
            ? "Tick the days you are open and set the hours (Server Time)."
            : "Tick the days you can host and set the hours (Server Time).";

        using var card = UiCard.Begin("schedule", CardStyle.Panel, "Schedule", hint);
        if (!card.Success)
            return;

        var isWide = ImGui.GetContentRegionAvail().X >= ScheduleLineWidth * ImGuiHelpers.GlobalScale;
        if (isWide)
            DrawScheduleHeadings();

        foreach (var day in DaysOfWeek)
        {
            using var id = ImRaii.PushId(day);
            if (isWide)
                DrawDayLine(day, _formSchedule[day]);
            else
                DrawStackedDay(day, _formSchedule[day]);
        }
    }

    private void DrawDetailsCard()
    {
        using var card = UiCard.Begin("details", CardStyle.Panel, "Details");
        if (!card.Success)
            return;

        if (_isVenue)
        {
            using var columns = UiColumns.Begin("choices", [1f, 1f], FieldStackWidth);
            DrawDataCentreCombo();
            columns.Next();
            DrawAudience();
        }
        else
        {
            UiNotice.DrawValue("Data Centre", _playerInfo.GetHomeDataCentre() ?? "Unknown (log in to detect)");
            DrawAudience();
        }

        UiCheckbox.Draw("bank", _isVenue ? "Offer a bank?" : "Want a bank provided?", ref _formBank);
        DrawGameChoices();
        DrawDescriptionField();
    }

    private void DrawDataCentreCombo()
    {
        using var combo = UiCombo.Begin("dataCentre", "Data Centre", _formDataCentre);
        if (!combo.Success)
            return;

        foreach (var dataCentre in GambaEventsTab.KnownDataCentres)
        {
            if (combo.Option(dataCentre, dataCentre == _formDataCentre))
                _formDataCentre = dataCentre;
        }
    }

    private void DrawAudience()
    {
        using var segments = UiSegments.Begin("audience", "Audience");
        for (var i = 0; i < NsfwOptions.Length; i++)
        {
            if (segments.Option(NsfwOptions[i], _formNsfw == i))
                _formNsfw = i;
        }
    }

    private void DrawGameChoices()
    {
        using var list = UiList.Begin();
        UiText.Draw(_isVenue ? "Games you need hosted" : "Games you want to host", Tone.Muted, TextSize.Small);
        GamePill.DrawSelector(GambaEventsTab.KnownGameTypes, _formGames, ImGui.GetContentRegionAvail().X);
    }

    private void DrawDescriptionField()
    {
        using var list = UiList.Begin();
        UiTextField.DrawMultiline("description", "Short description", ref _formDescription, LongestDescription + 1);

        var length = _formDescription.Length;
        var tone = length > LongestDescription ? Tone.Error : Tone.Muted;
        UiText.Draw($"{length} / {LongestDescription}", tone, TextSize.Small);
    }

    private void DrawFormActions()
    {
        using var disabled = ImRaii.Disabled(_isSubmitting);
        using var columns = UiColumns.Begin("formActions", [7f, 4f], ActionsStackWidth);
        if (UiButton.Draw("submit", FontAwesomeIcon.Check, SubmitLabel(), Variant.Success, ButtonSize.Large, true))
            Submit();

        columns.Next();
        if (!UiButton.Draw("cancel", FontAwesomeIcon.Times, "Cancel", Variant.Danger, ButtonSize.Large, true))
            return;

        _showForm = false;
        _formStatus = null;
    }

    private void ScrollToNewStatus(string? status)
    {
        if (status == _shownStatus)
            return;

        _shownStatus = status;
        if (!string.IsNullOrEmpty(status))
            ImGui.SetScrollHereY(1f);
    }

    private string SubmitLabel()
    {
        if (_isSubmitting)
            return "Saving...";

        return _editingId == null ? "Create Post" : "Save Changes";
    }

    private static void DrawScheduleHeadings()
    {
        using var columns = UiColumns.Begin("headings", ScheduleWeights, 0f);
        columns.Next();
        UiText.DrawFitted(StartHourLabel, Tone.Muted, TextSize.Small);
        columns.Next();
        UiText.DrawFitted(StartMinuteLabel, Tone.Muted, TextSize.Small);
        columns.Next();
        UiText.DrawFitted(EndHourLabel, Tone.Muted, TextSize.Small);
        columns.Next();
        UiText.DrawFitted(EndMinuteLabel, Tone.Muted, TextSize.Small);
    }

    private static void DrawDayLine(string day, DaySchedule schedule)
    {
        using var columns = UiColumns.Begin("line", ScheduleWeights, 0f);
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + (CheckboxDrop * ImGuiHelpers.GlobalScale));
        UiCheckbox.Draw("on", day, ref schedule.On);
        if (!schedule.On)
            return;

        columns.Next();
        DrawHour("startHour", string.Empty, ref schedule.StartHour);
        columns.Next();
        DrawMinute("startMinute", string.Empty, ref schedule.StartMinute);
        columns.Next();
        DrawHour("endHour", string.Empty, ref schedule.EndHour);
        columns.Next();
        DrawMinute("endMinute", string.Empty, ref schedule.EndMinute);
    }

    private static void DrawStackedDay(string day, DaySchedule schedule)
    {
        UiCheckbox.Draw("on", day, ref schedule.On);
        if (!schedule.On)
            return;

        using (var start = UiColumns.Begin("start", [1f, 1f], 0f))
        {
            DrawHour("startHour", StartHourLabel, ref schedule.StartHour);
            start.Next();
            DrawMinute("startMinute", StartMinuteLabel, ref schedule.StartMinute);
        }

        using var end = UiColumns.Begin("end", [1f, 1f], 0f);
        DrawHour("endHour", EndHourLabel, ref schedule.EndHour);
        end.Next();
        DrawMinute("endMinute", EndMinuteLabel, ref schedule.EndMinute);
    }

    private static void DrawHour(string id, string label, ref int hour) =>
        UiNumberField.Draw(id, label, ref hour, 0, LastHour);

    private static void DrawMinute(string id, string label, ref int minute) =>
        UiNumberField.Draw(id, label, ref minute, 0, LastMinute);

    private sealed class DaySchedule
    {
        public bool On;
        public int StartHour = 20;
        public int StartMinute;
        public int EndHour = 23;
        public int EndMinute;

        public void Reset()
        {
            On = false;
            StartHour = 20;
            StartMinute = 0;
            EndHour = 23;
            EndMinute = 0;
        }
    }
}
