using System;
using System.Collections.Generic;
using GambaWhere.Games;
using GambaWhere.Services;
using GambaWhere.State;

namespace GambaWhere.UI.Components;

public sealed class SessionRulesEditor : IDisposable
{
    private readonly SessionService _sessionService;
    private readonly HostSessions _sessions;
    private readonly Dictionary<string, IRuleConfig> _editors = new();

    public SessionRulesEditor(SessionService sessionService, HostSessions sessions)
    {
        _sessionService = sessionService;
        _sessions = sessions;

        GameCategories.Changed += OnCategoriesChanged;
    }

    public bool IsManual(SessionState session) => GetEditor(session) != null;

    public bool HasFields(SessionState session)
    {
        var editor = GetEditor(session);
        return editor != null && editor.HasFields;
    }

    public void Draw(SessionState session)
    {
        var editor = GetEditor(session);
        if (editor == null || !editor.Draw())
            return;

        var rules = PresetRules.Sendable(editor.ToApiPayload());
        _sessionService.UpdateSessionRules(session.EventId, rules, editor.SaveToPreset());
    }

    private void OnCategoriesChanged() => _editors.Clear();

    private IRuleConfig? GetEditor(SessionState session)
    {
        if (!string.IsNullOrEmpty(session.AutomaticRuleSourceName))
            return null;

        if (_editors.TryGetValue(session.EventId, out var existing))
            return existing;

        var editor = PresetRules.CreateRuleConfig(session.GameType);
        if (editor == null)
            return null;

        RemoveEndedSessions();

        var values = session.RuleValues ?? session.ActiveRules ?? new Dictionary<string, object>();
        editor.LoadFromPreset(values);
        _editors[session.EventId] = editor;
        return editor;
    }

    private void RemoveEndedSessions()
    {
        var endedIds = new List<string>();
        foreach (var eventId in _editors.Keys)
        {
            if (_sessions.Find(eventId) == null)
                endedIds.Add(eventId);
        }

        foreach (var eventId in endedIds)
            _editors.Remove(eventId);
    }

    public void Dispose()
    {
        GameCategories.Changed -= OnCategoriesChanged;
    }
}
