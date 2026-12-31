using System;
using System.Collections.Generic;
using Dalamud.Interface.Utility.Raii;
using GambaWhere.Games;
using GambaWhere.State;
using GambaWhere.UI.Components;
using PluginUI.Components;
using PluginUI.Fonts;
using PluginUI.Layout;
using PluginUI.Theme;

namespace GambaWhere.UI.Tabs;

public partial class HostGambaTab
{
    private const float RuleListStackWidth = 480f;

    private void DrawRulesCard()
    {
        using var card = UiCard.Begin("rules", CardStyle.Panel, "Game Rules");
        if (!card.Success)
            return;

        var sources = GetSources();
        if (sources.Count == 0)
        {
            _form.RuleConfig?.Draw();
            return;
        }

        DrawRuleSourcePicker(sources);
        UiDivider.Draw();
        DrawSourceRules(sources);
    }

    private void DrawRuleSourcePicker(IReadOnlyList<HostRuleSource> sources)
    {
        if (_form.SelectedRuleSourceIndex < 0 || _form.SelectedRuleSourceIndex > sources.Count)
            _form.SelectedRuleSourceIndex = 0;

        var selected = _form.SelectedRuleSourceIndex;
        using (var segments = UiSegments.Begin("ruleSource", "Rules Source"))
        {
            if (segments.Option("Manual", selected == 0))
                _form.SelectedRuleSourceIndex = 0;

            for (var i = 0; i < sources.Count; i++)
            {
                using var id = ImRaii.PushId(i);
                var index = i + 1;
                if (segments.Option(sources[i].Name, selected == index, !sources[i].IsLive))
                    _form.SelectedRuleSourceIndex = index;
            }
        }
    }

    private void DrawSourceRules(IReadOnlyList<HostRuleSource> sources)
    {
        if (_form.SelectedRuleSourceIndex == 0)
        {
            _form.RuleConfig?.Draw();
            return;
        }

        var source = sources[_form.SelectedRuleSourceIndex - 1];
        var liveRules = source.GetRules();

        if (liveRules == null || liveRules.Count == 0)
        {
            UiNotice.Draw($"{source.Name} isn't running right now.", Tone.Warning);
            UiText.Draw("Its rules will be read when the session starts.", Tone.Muted, TextSize.Small);
            return;
        }

        DrawRuleList(liveRules);
    }

    private IReadOnlyList<HostRuleSource> GetSources() =>
        GetHostAutomaticRuleSources?.Invoke() ?? Array.Empty<HostRuleSource>();

    private Dictionary<string, object> ResolveRulesSnapshot(out string? automaticSourceName)
    {
        automaticSourceName = null;

        if (_form.SelectedRuleSourceIndex > 0)
        {
            var sources = GetSources();
            var idx = _form.SelectedRuleSourceIndex - 1;
            if (idx >= 0 && idx < sources.Count)
            {
                automaticSourceName = sources[idx].Name;

                var autoRules = sources[idx].GetRules();
                return autoRules is { Count: > 0 }
                    ? new Dictionary<string, object>(autoRules)
                    : new Dictionary<string, object>();
            }
        }

        return PresetRules.Sendable(_form.RuleConfig?.ToApiPayload() ?? new());
    }

    private void ResolveRuleSource(out string? automaticSourceName, out string? presetName)
    {
        automaticSourceName = null;
        presetName = null;

        if (_form.SelectedRuleSourceIndex > 0)
        {
            var sources = GetSources();
            var index = _form.SelectedRuleSourceIndex - 1;
            if (index >= 0 && index < sources.Count)
            {
                automaticSourceName = sources[index].Name;
                return;
            }
        }

        var gameType = GameTypes[_form.SelectedGameIndex];
        var presets = GetOrInitPresets(gameType);
        if (_form.SelectedPresetIndex >= 0 && _form.SelectedPresetIndex < presets.Count)
            presetName = presets[_form.SelectedPresetIndex].Name;
    }

    private static void DrawRuleList(Dictionary<string, object> rules)
    {
        using var columns = UiColumns.Begin("ruleList", [1f, 1f], RuleListStackWidth);
        RuleList.Draw(rules);
    }
}
