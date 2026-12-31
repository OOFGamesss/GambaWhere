using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Interface;
using PluginUI.Components;
using PluginUI.Theme;

namespace GambaWhere.UI.Components;

public static class VenueSearchCombo
{
    private const string NoVenue = "No Venue";
    private const int MaximumShown = 200;

    private static volatile string[] _venues = [];
    private static List<string> _filtered = [];
    private static volatile bool _filterDirty;
    private static string _search = string.Empty;
    private static string _appliedSearch = string.Empty;
    private static string? _openId;

    public static void SetVenues(string[] venues)
    {
        _venues = venues.OrderBy(v => v, StringComparer.OrdinalIgnoreCase).ToArray();
        _filterDirty = true;
    }

    public static bool Draw(string id, string label, ref string? selectedVenueName, List<string> favourites, Action onFavouriteChanged)
    {
        using var combo = UiSearchCombo.Begin(id, label, selectedVenueName ?? NoVenue, ref _search, "Search venues...");
        if (!combo.Success)
        {
            ForgetSearch(id);
            return false;
        }

        _openId = id;
        RefreshFilter();

        var changed = false;
        if (combo.Option(NoVenue, selectedVenueName == null))
        {
            selectedVenueName = null;
            changed = true;
        }

        changed |= DrawVenues(combo, true, ref selectedVenueName, favourites, onFavouriteChanged);
        changed |= DrawVenues(combo, false, ref selectedVenueName, favourites, onFavouriteChanged);
        if (_filtered.Count == 0)
            combo.Empty("No venues match.");

        return changed;
    }

    private static bool DrawVenues(
        UiSearchCombo.Scope combo,
        bool drawFavourites,
        ref string? selectedVenueName,
        List<string> favourites,
        Action onFavouriteChanged)
    {
        var changed = false;

        foreach (var venue in _filtered)
        {
            var isFavourite = IsFavourite(venue, favourites);
            if (isFavourite != drawFavourites)
                continue;

            var isSelected = string.Equals(venue, selectedVenueName, StringComparison.OrdinalIgnoreCase);
            var tone = isFavourite ? Tone.Error : Tone.Disabled;
            var tooltip = isFavourite ? "Remove from favourites" : "Add to favourites";
            if (combo.OptionWithAction(venue, isSelected, FontAwesomeIcon.Heart, tone, tooltip, out var isToggled))
            {
                selectedVenueName = venue;
                changed = true;
            }

            if (!isToggled)
                continue;

            ToggleFavourite(venue, isFavourite, favourites);
            onFavouriteChanged();
            break;
        }

        return changed;
    }

    private static bool IsFavourite(string venue, List<string> favourites)
    {
        foreach (var favourite in favourites)
        {
            if (string.Equals(favourite, venue, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static void ToggleFavourite(string venue, bool isFavourite, List<string> favourites)
    {
        if (isFavourite)
            favourites.RemoveAll(v => string.Equals(v, venue, StringComparison.OrdinalIgnoreCase));
        else
            favourites.Add(venue);
    }

    private static void ForgetSearch(string id)
    {
        if (_openId != id)
            return;

        _openId = null;
        _search = string.Empty;
    }

    private static void RefreshFilter()
    {
        if (!_filterDirty && _search == _appliedSearch)
            return;

        _filterDirty = false;
        _appliedSearch = _search;
        _filtered = _venues
            .Where(v => v.Contains(_search.Trim(), StringComparison.OrdinalIgnoreCase))
            .Take(MaximumShown)
            .ToList();
    }
}
