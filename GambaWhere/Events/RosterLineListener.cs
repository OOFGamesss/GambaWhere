using System;
using Dalamud.Game.Chat;
using Dalamud.Plugin.Services;
using GambaWhere.Services;
using GambaWhere.Utility;

namespace GambaWhere.Events;

public sealed class RosterLineListener : IDisposable
{
    private readonly IChatGui _chatGui;
    private readonly JoinedGamesService _joinedGames;

    public RosterLineListener(IChatGui chatGui, JoinedGamesService joinedGames)
    {
        _chatGui = chatGui;
        _joinedGames = joinedGames;

        _chatGui.ChatMessage += OnChatMessage;
    }

    private void OnChatMessage(IHandleableChatMessage message)
    {
        if (_joinedGames.Games.Count == 0)
            return;

        var names = RosterLine.ReadNames(message.Message.TextValue);
        if (names.Count > 0)
            _joinedGames.LearnNames(names);
    }

    public void Dispose() => _chatGui.ChatMessage -= OnChatMessage;
}
